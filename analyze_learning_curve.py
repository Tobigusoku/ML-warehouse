"""Validate and summarize the Small_2Gate learning-curve checkpoint evaluation.

Outputs CSV files under results/learning_curve_analysis_v1. With matplotlib
available, also writes the figure under docs/images for the experiment memo.
"""

from __future__ import annotations

import argparse
import csv
import json
import re
import statistics
from collections import defaultdict
from pathlib import Path


ROOT = Path(__file__).resolve().parent
CONFIGS = ("None_v4", "STseparated_successRoute_v3")
ORIGINAL_MILESTONES = (1, 2, 5, 10, 20, 35, 50)
FIVE_SEED_MILESTONES = (10, 15, 20, 25, 30, 35, 40, 45, 50)
DEFAULT_SEEDS = (1, 2, 3)
TRIAL_SEEDS = (1, 2, 3, 4, 5)
THRESHOLDS = (150, 200, 210)
EVALUATION_ID = "learning_curve_v1"
COUNT_FIELDS = (
    "completed_tasks", "collision_free_completed_tasks", "agent_collisions",
    "wall_collisions", "shelf_collisions",
)


def require(condition: bool, message: str) -> None:
    if not condition:
        raise ValueError(message)


def read_json(path: Path) -> dict:
    return json.loads(path.read_text(encoding="utf-8-sig"))


def checkpoint_dirs(run_dir: Path, run_id: str) -> dict[int, Path]:
    result_root = run_dir / "checkpoint_tests" / EVALUATION_ID
    require(result_root.is_dir(), f"checkpoint result folder missing: {result_root}")
    result = {}
    pattern = re.compile(rf"{re.escape(run_id)}_step_(\d+)$")
    for path in result_root.iterdir():
        if not path.is_dir():
            continue
        match = pattern.fullmatch(path.name)
        if match and (path / "completed_checkpoint.json").is_file():
            step = int(match.group(1))
            require(step not in result, f"duplicate checkpoint step: {path}")
            result[step] = path
    require(result, f"no completed checkpoint folders under {result_root}")
    return result


def read_trials(results_root: Path, trainer_seeds: tuple[int, ...]) -> list[dict]:
    trials = []
    expected_trials = 0
    for config in CONFIGS:
        for seed in trainer_seeds:
            run_id = f"wh_small2Gate_curve_{config}_{seed:02d}"
            run_dir = results_root / config / run_id
            training = read_json(run_dir / "unity_experiment.json")
            require(training["runId"] == run_id and training["presetId"] == config
                    and training["trainerSeed"] == str(seed),
                    f"training record mismatch: {run_dir}")
            available = checkpoint_dirs(run_dir, run_id)
            chosen = {}
            for step in available:
                million = (step + 500_000) // 1_000_000
                require(1 <= million <= 50 and
                        abs(step - million * 1_000_000) <= 500_000 and
                        million not in chosen,
                        f"unexpected or duplicate checkpoint step: {run_id}, {step}")
                chosen[million] = step
            required = (ORIGINAL_MILESTONES if trainer_seeds == DEFAULT_SEEDS
                        else FIVE_SEED_MILESTONES)
            require(set(required).issubset(chosen),
                    f"missing required checkpoints for {run_id}: {sorted(set(required) - chosen.keys())}")
            expected_trials += len(chosen) * len(TRIAL_SEEDS)
            for million, step in sorted(chosen.items()):
                model_dir = available[step]
                model_name = model_dir.name
                require((run_dir / "WarehouseRobot" / f"WarehouseRobot-{step}.onnx").is_file(),
                        f"original checkpoint missing: {run_id}, {step}")

                marker = read_json(model_dir / "completed_checkpoint.json")
                require(marker["modelName"] == model_name and marker["runId"] == run_id
                        and marker["configId"] == config and marker["evaluationId"] == EVALUATION_ID
                        and marker["trialsPerModel"] == len(TRIAL_SEEDS)
                        and marker["stopCondition"] == "FixedDuration"
                        and marker["durationSecondsPerTrial"] == 300
                        and marker["reseedEachTrial"] is True
                        and marker["baseTrialSeed"] == TRIAL_SEEDS[0]
                        and marker["deterministicInference"] is True,
                        f"completion marker settings mismatch: {model_dir}")

                test = read_json(model_dir / "test_experiment.json")
                require(test["modelName"] == model_name and test["trainingRunId"] == run_id
                        and test["trainingPresetId"] == config and test["appliedPresetId"] == config
                        and test["matchesTrainingConfig"] is True
                        and test["trainingEnvironmentPresetId"] == "Small_2Gate_12Shelves"
                        and test["appliedEnvironmentPresetId"] == "Small_2Gate_12Shelves"
                        and test["effectiveAgentCount"] == 16
                        and test["environmentInstanceCount"] == 1
                        and test["trialsPerModel"] == len(TRIAL_SEEDS)
                        and test["durationSecondsPerTrial"] == 300
                        and test["reseedEachTrial"] is True
                        and test["baseTrialSeed"] == TRIAL_SEEDS[0]
                        and test["deterministicInference"] is True,
                        f"test provenance mismatch: {model_dir}")

                with (model_dir / "logTest.csv").open(encoding="utf-8-sig", newline="") as handle:
                    rows = list(csv.DictReader(handle))
                require(len(rows) == len(TRIAL_SEEDS),
                        f"expected {len(TRIAL_SEEDS)} trial rows: {model_dir}")
                for number, row in enumerate(rows, 1):
                    require(row["model"] == model_name and int(row["trial"]) == number
                            and int(row["trial_seed"]) == TRIAL_SEEDS[number - 1]
                            and row["stop_condition"] == "FixedDuration"
                            and row["stop_reason"] == "simulation_duration_target"
                            and abs(float(row["simulation_seconds"]) - 300) < 0.01,
                            f"incomplete or mismatched trial {number}: {model_dir}")
                    record = {
                        "config": config, "trainer_seed": seed,
                        "milestone_million": million, "actual_step": step,
                        "run_id": run_id, "model": model_name,
                        "trial_seed": TRIAL_SEEDS[number - 1],
                    }
                    for field in COUNT_FIELDS:
                        record[field] = int(row[field])
                    trials.append(record)
    require(len(trials) == expected_trials,
            "trial count mismatch")
    return trials


def summarize(trials: list[dict], trainer_seeds: tuple[int, ...]) -> tuple[list[dict], list[dict]]:
    groups = defaultdict(list)
    for trial in trials:
        groups[(trial["config"], trial["trainer_seed"], trial["milestone_million"])].append(trial)
    seeds = []
    for (config, trainer_seed, million), rows in sorted(groups.items()):
        totals = {field: sum(row[field] for row in rows) for field in COUNT_FIELDS}
        seeds.append({
            "config": config, "trainer_seed": trainer_seed, "milestone_million": million,
            "actual_step": rows[0]["actual_step"],
            "mean_completed": totals["completed_tasks"] / len(rows),
            "mean_collision_free_completed": totals["collision_free_completed_tasks"] / len(rows),
            "mean_agent_collisions": totals["agent_collisions"] / len(rows),
            "mean_wall_collisions": totals["wall_collisions"] / len(rows),
            "mean_shelf_collisions": totals["shelf_collisions"] / len(rows),
            "agent_collisions_per_completed": (
                totals["agent_collisions"] / totals["completed_tasks"]
                if totals["completed_tasks"] else ""
            ),
        })

    by_config_million = defaultdict(list)
    for row in seeds:
        by_config_million[(row["config"], row["milestone_million"])].append(row)
    overall = []
    for (config, million), rows in sorted(by_config_million.items()):
        # Exploratory checkpoints can exist for only the runs bracketing 150 tasks.
        if len(rows) < len(trainer_seeds):
            continue
        require(len(rows) == len(trainer_seeds), f"duplicate seed: {config}, {million}M")
        completed = [row["mean_completed"] for row in rows]
        contacts = [row["mean_agent_collisions"] for row in rows]
        overall.append({
            "config": config, "milestone_million": million,
            "mean_completed": statistics.mean(completed),
            "min_seed_completed": min(completed), "max_seed_completed": max(completed),
            "mean_agent_collisions": statistics.mean(contacts),
            "agent_collisions_per_completed": (
                statistics.mean(row["agent_collisions_per_completed"] for row in rows)
                if all(row["agent_collisions_per_completed"] != "" for row in rows) else ""
            ),
        })
    return seeds, overall


def threshold_summary(seeds: list[dict], trainer_seeds: tuple[int, ...]) -> list[dict]:
    """Report first observed checkpoint reaching each target; do not interpolate."""
    result = []
    for config in CONFIGS:
        for seed in trainer_seeds:
            curve = sorted((row for row in seeds if row["config"] == config and
                            row["trainer_seed"] == seed), key=lambda row: row["actual_step"])
            require(curve, f"incomplete curve: {config}, {seed}")
            for threshold in THRESHOLDS:
                first = next((row for row in curve if row["mean_completed"] >= threshold), None)
                result.append({
                    "config": config, "trainer_seed": seed,
                    "threshold_completed_per_300s": threshold,
                    "reached_by_50m": first is not None,
                    "first_observed_milestone_million": (
                        first["milestone_million"] if first else ""
                    ),
                    "first_observed_actual_step": first["actual_step"] if first else "",
                    "last_observed_step": curve[-1]["actual_step"],
                })
    return result


def write_csv(path: Path, rows: list[dict]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", encoding="utf-8", newline="") as handle:
        writer = csv.DictWriter(handle, fieldnames=rows[0].keys())
        writer.writeheader()
        writer.writerows(rows)


def plot(seeds: list[dict], overall: list[dict], trainer_seeds: tuple[int, ...],
         output: Path) -> bool:
    try:
        import matplotlib
        matplotlib.use("Agg")
        import matplotlib.pyplot as plt
    except ImportError:
        return False

    colors = {CONFIGS[0]: "#3569a3", CONFIGS[1]: "#dc7b2c"}
    labels = {CONFIGS[0]: "None", CONFIGS[1]: "ST success-route"}
    common_milestones = sorted(set(r["milestone_million"] for r in overall
                                   if r["config"] == CONFIGS[0]) &
                               set(r["milestone_million"] for r in overall
                                   if r["config"] == CONFIGS[1]))
    figure, (top, bottom) = plt.subplots(2, 1, figsize=(10, 8), sharex=True,
                                          gridspec_kw={"height_ratios": [2, 1]})
    for config in CONFIGS:
        for seed in trainer_seeds:
            rows = sorted((r for r in seeds if r["config"] == config and
                           r["trainer_seed"] == seed and
                           r["milestone_million"] in common_milestones),
                          key=lambda r: r["milestone_million"])
            top.plot([r["milestone_million"] for r in rows],
                     [r["mean_completed"] for r in rows], color=colors[config],
                     alpha=0.35, linewidth=1.5, marker="o", markersize=3)
        rows = sorted((r for r in overall if r["config"] == config and
                       r["milestone_million"] in common_milestones),
                      key=lambda r: r["milestone_million"])
        top.plot([r["milestone_million"] for r in rows],
                 [r["mean_completed"] for r in rows], color=colors[config],
                 linewidth=3, marker="o", label=f"{labels[config]} mean")

    lookup = {(r["config"], r["trainer_seed"], r["milestone_million"]): r for r in seeds}
    mean_lookup = {(r["config"], r["milestone_million"]): r for r in overall}
    seed_styles = (("-", "o"), ("--", "s"), (":", "^"), ("-.", "D"), ("--", "v"))
    for index, seed in enumerate(trainer_seeds):
        differences = [lookup[(CONFIGS[1], seed, million)]["mean_completed"] -
                       lookup[(CONFIGS[0], seed, million)]["mean_completed"]
                       for million in common_milestones]
        line_style, marker = seed_styles[index % len(seed_styles)]
        bottom.plot(common_milestones, differences, color="#777777", alpha=0.7,
                    linewidth=1.5, linestyle=line_style, marker=marker, markersize=4,
                    label=f"trainer seed {seed}")
    bottom.plot(common_milestones,
                [mean_lookup[(CONFIGS[1], million)]["mean_completed"] -
                 mean_lookup[(CONFIGS[0], million)]["mean_completed"]
                 for million in common_milestones],
                color="#1a1a1a", linewidth=3, marker="o", label="mean difference")
    bottom.axhline(0, color="#555555", linestyle="--", linewidth=1)
    top.set_ylabel("Completed tasks / 300 simulated seconds")
    bottom.set_ylabel("ST - None completed tasks")
    bottom.set_xlabel("Training steps (millions; log scale)")
    top.set_title("Small 2-gate warehouse: checkpoint evaluation\n"
                  f"{len(trainer_seeds)} trainer seeds x 5 trial seeds, 16 agents")
    for axis in (top, bottom):
        axis.set_xscale("log")
        axis.set_xticks(common_milestones)
        axis.set_xticklabels([str(value) for value in common_milestones], fontsize=8)
        axis.grid(True, alpha=0.25)
    top.legend(loc="upper left")
    bottom.legend(loc="upper left", ncol=2, fontsize=8)
    figure.tight_layout()
    output.parent.mkdir(parents=True, exist_ok=True)
    figure.savefig(output, dpi=180)
    plt.close(figure)
    return True


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--results", type=Path, default=ROOT / "results")
    parser.add_argument("--trainer-seeds", default=",".join(map(str, DEFAULT_SEEDS)),
                        help="Comma-separated completed training seeds, e.g. 1,2,3,4,5")
    args = parser.parse_args()
    try:
        trainer_seeds = tuple(int(part.strip()) for part in args.trainer_seeds.split(","))
    except ValueError as error:
        parser.error(f"invalid --trainer-seeds: {error}")
    if not trainer_seeds or any(seed < 0 for seed in trainer_seeds) or \
            len(set(trainer_seeds)) != len(trainer_seeds):
        parser.error("--trainer-seeds must contain distinct nonnegative integers")
    trials = read_trials(args.results, trainer_seeds)
    seeds, overall = summarize(trials, trainer_seeds)
    thresholds = threshold_summary(seeds, trainer_seeds)
    suffix = ("" if trainer_seeds == DEFAULT_SEEDS else
              "_seeds_" + "_".join(f"{seed:02d}" for seed in trainer_seeds))
    output = args.results / f"learning_curve_analysis_v1{suffix}"
    write_csv(output / "trials.csv", trials)
    write_csv(output / "seed_summary.csv", seeds)
    write_csv(output / "config_summary.csv", overall)
    write_csv(output / "threshold_summary.csv", thresholds)
    figure = ROOT / "docs" / "images" / f"small_2gate_learning_curve_v1{suffix}.png"
    plotted = plot(seeds, overall, trainer_seeds, figure)
    print(f"Validated {len(trials)} trials, {len(seeds)} seed-checkpoint groups, "
          f"{len(overall)} config-checkpoint groups")
    print(f"CSV: {output}")
    print(f"Figure: {figure if plotted else 'matplotlib unavailable'}")
    shared = sorted(set(row["milestone_million"] for row in overall
                        if row["config"] == CONFIGS[0]) &
                    set(row["milestone_million"] for row in overall
                        if row["config"] == CONFIGS[1]))
    for million in shared:
        none = next(row for row in overall if row["config"] == CONFIGS[0]
                    and row["milestone_million"] == million)
        st = next(row for row in overall if row["config"] == CONFIGS[1]
                  and row["milestone_million"] == million)
        print(f"{million:2d}M: None {none['mean_completed']:.1f}, "
              f"ST {st['mean_completed']:.1f}, delta {st['mean_completed'] - none['mean_completed']:+.1f}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
