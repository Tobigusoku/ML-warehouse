"""Rebuild the three-method AROB analysis from the shared trial CSV.

With --collect, rebuild the input from the original workspace evaluation logs.
Requires numpy, scipy and matplotlib. Run from any working directory.
"""

from __future__ import annotations

import argparse
import csv
import hashlib
from itertools import combinations
from pathlib import Path
import statistics

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
from scipy import integrate, stats

from analyze_learning_curve import COUNT_FIELDS, ROOT, read_json, require, summarize, write_csv


EXPERIMENTS = ROOT / "docs" / "experiments"
DATA = EXPERIMENTS / "data" / "evap001_comparison"
IMAGES = ROOT / "docs" / "images" / "evap001_comparison"
CONFIGS = ("None_v4", "STseparated_step_evap001", "STseparated_successRoute_v3")
LABELS = ("No pheromone", "Every-step ST", "Completion-only ST")
SHORT_LABELS = ("None", "Every-step", "Completion-only")
STEPS = (1, 2, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50)
SEEDS = tuple(range(1, 11))
TRIAL_SEEDS = (1, 2, 3, 4, 5)
STYLES = (("#404040", "o", "--"), ("#A54A00", "^", "-."), ("#0072AD", "s", "-"))
RATE_FIELDS = {
    "agent_per_task": "agent_collisions",
    "shelf_per_task": "shelf_collisions",
    "wall_per_task": "wall_collisions",
    "collision_free_fraction": "collision_free_completed_tasks",
}
INTEGER_FIELDS = (*COUNT_FIELDS, "trainer_seed", "milestone_million", "actual_step", "trial_seed")


def read_csv(path: Path) -> list[dict]:
    with path.open(encoding="utf-8-sig", newline="") as handle:
        return list(csv.DictReader(handle))


def raw_directory(results: Path, record: dict) -> Path:
    config, run, model = (record[field] for field in ("config", "run_id", "model"))
    if config == CONFIGS[1]:
        if record["milestone_million"] == 50:
            return results / "evap001_eval_v1" / config / run
        results /= "curve001"
    return results / config / run / "checkpoint_tests" / "learning_curve_v1" / model


def collect() -> None:
    results = ROOT / "results"
    curve_job = results / "curve001"
    final_job = results / "evap001_eval_v1"
    require("110 checkpoints, 550 trials" in (curve_job / "completed.txt").read_text(), "Curve job incomplete")
    require("10 final models, 50 successful trials" in (final_job / "completed.txt").read_text(), "50M job incomplete")
    curve_plan = {(row["seed"], row["million"]): row for row in read_json(curve_job / "plan.json")}
    final_plan = {row["seed"]: row for row in read_json(final_job / "plan.json")}
    require(set(curve_plan) == {(s, t) for s in SEEDS for t in STEPS}, "Incomplete curve plan")
    require(set(final_plan) == set(SEEDS), "Incomplete final plan")

    legacy = EXPERIMENTS / "data" / "learning_curve_v1" / "trials.csv"
    records = [
        {name: int(value) if name in INTEGER_FIELDS else value for name, value in row.items()}
        for row in read_csv(legacy)
    ]
    expected = {(r["config"], r["trainer_seed"], r["milestone_million"], r["trial_seed"]): r for r in records}
    require(len(expected) == len(records) == 1200, "Legacy input does not contain 1,200 unique trials")
    for config in CONFIGS:
        for seed in SEEDS:
            for step in STEPS:
                if config == CONFIGS[1]:
                    plan = curve_plan[seed, step]
                    actual = plan["step"]
                    run = plan["model"]
                    model = run if step == 50 else f"{run}_step_{actual:09d}"
                    if step == 50:
                        final = final_plan[seed]
                        require(final["model"] == run and final["final_step"] == actual
                                and final["onnx_sha256"] == plan["onnx_sha256"], f"50M plan mismatch: {run}")
                    original = results / config / run / "WarehouseRobot" / f"WarehouseRobot-{actual}.onnx"
                    require(hashlib.sha256(original.read_bytes()).hexdigest() == plan["onnx_sha256"],
                            f"Checkpoint checksum mismatch: {original}")
                else:
                    prior = expected[config, seed, step, 1]
                    run, model, actual = prior["run_id"], prior["model"], prior["actual_step"]
                record = dict(config=config, trainer_seed=seed, milestone_million=step,
                              actual_step=actual, run_id=run, model=model)
                directory = raw_directory(results, record)
                metadata = read_json(directory / "test_experiment.json")
                require(metadata["modelName"] == model and metadata["trainingRunId"] == run
                        and metadata["matchesTrainingConfig"] is True
                        and metadata["trainingPresetId"] == metadata["appliedPresetId"] == config
                        and metadata["trainingEnvironmentPresetId"] == metadata["appliedEnvironmentPresetId"]
                        == "Small_2Gate_12Shelves"
                        and metadata["effectiveAgentCount"] == 16 and metadata["environmentInstanceCount"] == 1
                        and metadata["trialsPerModel"] == 5 and metadata["durationSecondsPerTrial"] == 300
                        and metadata["reseedEachTrial"] is True and metadata["baseTrialSeed"] == 1
                        and metadata["deterministicInference"] is True
                        and not metadata.get("pheromoneObservationsMasked", False),
                        f"Test settings mismatch: {directory}")
                if config == CONFIGS[1]:
                    require(metadata["appliedPresetContentHash"] == plan["preset_hash"]
                            and metadata["appliedEnvironmentPresetContentHash"] == plan["environment_hash"],
                            f"Preset checksum mismatch: {directory}")
                raw = read_csv(directory / "logTest.csv")
                require(len(raw) == 5, f"Trial count mismatch: {directory}")
                for trial_seed, row in zip(TRIAL_SEEDS, raw, strict=True):
                    require(row["model"] == model and int(row["trial"]) == int(row["trial_seed"]) == trial_seed
                            and row["stop_condition"] == "FixedDuration"
                            and row["stop_reason"] == "simulation_duration_target"
                            and abs(float(row["simulation_seconds"]) - 300) < .01,
                            f"Trial did not complete as expected: {directory}, {trial_seed}")
                    trial = dict(record, trial_seed=trial_seed, **{field: int(row[field]) for field in COUNT_FIELDS})
                    if config == CONFIGS[1]:
                        records.append(trial)
                    else:
                        require(trial == expected[config, seed, step, trial_seed], "Legacy trial mismatch")
    records.sort(key=lambda r: (CONFIGS.index(r["config"]), r["trainer_seed"], r["milestone_million"], r["trial_seed"]))
    write_csv(DATA / "trials.csv", records)


def index_rows(rows: list[dict], fields: tuple[str, ...]) -> dict:
    indexed = {tuple(row[field] for field in fields): row for row in rows}
    require(len(indexed) == len(rows), f"Duplicate keys for {fields}")
    return indexed


def analyze() -> tuple[dict, ...]:
    trials = [{key: int(value) if key in INTEGER_FIELDS else value for key, value in row.items()}
              for row in read_csv(DATA / "trials.csv")]
    trial_index = index_rows(trials, ("config", "trainer_seed", "milestone_million", "trial_seed"))
    require(set(trial_index) == {(c, s, t, u) for c in CONFIGS for s in SEEDS for t in STEPS for u in TRIAL_SEEDS},
            "Expected all 1,800 trials")
    means, _ = summarize(trials, SEEDS)
    model_index = index_rows(means, ("config", "trainer_seed", "milestone_million"))
    selected, selection, auc_rows = {}, [], []
    for config in CONFIGS:
        final = {seed: model_index[config, seed, 50]["mean_completed"] for seed in SEEDS}
        median = statistics.median(final.values())
        nearest = sorted(SEEDS, key=lambda seed: (abs(final[seed] - median), seed))
        for size in (6, 8):
            selected[config, size] = tuple(sorted(nearest[:size]))
        for seed in SEEDS:
            selection.append(dict(config=config, trainer_seed=seed, completed_50m=final[seed], median_50m=median,
                                  distance_from_median=abs(final[seed] - median),
                                  selected_median6=seed in selected[config, 6],
                                  selected_median8=seed in selected[config, 8]))
            trajectory = [model_index[config, seed, step]["mean_completed"] for step in STEPS]
            area = integrate.trapezoid(trajectory, STEPS) / (STEPS[-1] - STEPS[0])
            auc_rows.append(dict(config=config, trainer_seed=seed, time_weighted_completed=area))

    curves = []
    for cohort, size in (("all10", 10), ("median8", 8), ("median6", 6)):
        for config in CONFIGS:
            seeds = SEEDS if cohort == "all10" else selected[config, size]
            for step in STEPS:
                runs = [model_index[config, seed, step] for seed in seeds]
                rows = [trial_index[config, seed, step, u] for seed in seeds for u in TRIAL_SEEDS]
                total = {field: sum(row[field] for row in rows) for field in COUNT_FIELDS}
                rates = {key: total[field] / total["completed_tasks"] if total["completed_tasks"] else ""
                         for key, field in RATE_FIELDS.items()}
                curves.append(dict(cohort=cohort, config=config, milestone_million=step, n_seeds=len(seeds),
                                   n_trials=len(rows), **{f"mean_{field}": value / len(rows)
                                                          for field, value in total.items()},
                                   sd_completed_tasks=statistics.stdev(run["mean_completed"] for run in runs),
                                   **rates))
    curve_index = index_rows(curves, ("cohort", "config", "milestone_million"))
    auc = index_rows(auc_rows, ("config", "trainer_seed"))

    def outcome(config: str, seed: int, metric: str, step: int) -> float:
        if metric == "time_weighted_completed":
            return auc[config, seed][metric]
        row = model_index[config, seed, step]
        if metric == "completed_tasks":
            return row["mean_completed"]
        mean_field = "mean_" + RATE_FIELDS[metric]
        if metric == "collision_free_fraction":
            mean_field = "mean_collision_free_completed"
        return row[mean_field] / row["mean_completed"] if row["mean_completed"] else np.nan

    contrasts = [
        ("final_50m", "completed_tasks", 50),
        ("trajectory_auc", "time_weighted_completed", 0),
        *(("checkpoint_exploratory", "completed_tasks", t) for t in STEPS if t != 50),
        *(("rates_50m", key, 50) for key in RATE_FIELDS),
    ]
    comparisons = []
    for family, metric, step in contrasts:
        for reference, comparison in combinations(CONFIGS, 2):
            reference_values = [outcome(reference, seed, metric, step) for seed in SEEDS]
            comparison_values = [outcome(comparison, seed, metric, step) for seed in SEEDS]
            x = np.asarray(reference_values)
            y = np.asarray(comparison_values)
            x, y = x[np.isfinite(x)], y[np.isfinite(y)]
            test = stats.ttest_ind(y, x, equal_var=False)
            interval = test.confidence_interval()
            comparisons.append(dict(family=family, metric=metric, milestone_million=step or "",
                                    reference=reference, comparison=comparison,
                                    n_reference=len(x), n_comparison=len(y),
                                    mean_reference=x.mean(), mean_comparison=y.mean(),
                                    difference=y.mean() - x.mean(), ci95_low=interval.low,
                                    ci95_high=interval.high, p_raw=test.pvalue, p_holm=0.0))
    for family in dict.fromkeys(item["family"] for item in comparisons):
        tests = sorted((item for item in comparisons if item["family"] == family), key=lambda item: item["p_raw"])
        adjusted = 0.0
        for i, test in enumerate(tests):
            adjusted = max(adjusted, min(1.0, (len(tests) - i) * test["p_raw"]))
            test["p_holm"] = adjusted
    for name, rows in (("seed_summary", means), ("seed_selection", selection), ("checkpoint_summary", curves),
                       ("trajectory_auc", auc_rows), ("comparisons", comparisons)):
        write_csv(DATA / f"{name}.csv", rows)
    return curve_index, model_index, auc, comparisons


def figures(curves: dict, models: dict) -> None:
    plt.rcParams.update({"font.family": "DejaVu Serif", "font.size": 7.4,
                         "axes.spines.top": False, "axes.spines.right": False,
                         "svg.hashsalt": "arob2027_evap001"})

    def save(figure, name: str) -> None:
        svg = IMAGES / f"{name}.svg"
        figure.savefig(svg, metadata={"Date": None})
        lines = svg.read_text(encoding="utf-8").splitlines()
        svg.write_text("".join(f"{line.rstrip()}\n" for line in lines), encoding="utf-8", newline="\n")
        figure.savefig(IMAGES / f"{name}.png", dpi=600)
        plt.close(figure)

    for cohort in ("all10", "median8"):
        fig, ax = plt.subplots(figsize=(81 / 25.4, 54 / 25.4))
        fig.subplots_adjust(left=.179, right=.975, bottom=.205, top=.98)
        labels = ("None", *LABELS[1:]) if cohort == "median8" else LABELS
        for config, label, (color, marker, style) in zip(CONFIGS, labels, STYLES):
            rows = [curves[cohort, config, step] for step in STEPS]
            averages = np.array([row["mean_completed_tasks"] for row in rows])
            sd = np.array([row["sd_completed_tasks"] for row in rows])
            ax.fill_between(STEPS, averages - sd, averages + sd, color=color, alpha=.12, lw=0)
            ax.plot(STEPS, averages, color=color, marker=marker, linestyle=style, lw=1.1, ms=3, label=label)
        ax.set(xlabel="Training steps (millions)", ylabel="Completed tasks per 300 s",
               xticks=[1, 10, 20, 30, 40, 50], ylim=(0, 360))
        ax.grid(axis="y", alpha=.25)
        ax.legend(loc="upper left", frameon=False, borderpad=.1, handlelength=2.4, fontsize=6.9)
        save(fig, f"learning_curve_{cohort}")

    fig, ax = plt.subplots(figsize=(81 / 25.4, 52 / 25.4))
    fig.subplots_adjust(left=.18, right=.98, bottom=.16, top=.97)
    for i, (config, (color, marker, _)) in enumerate(zip(CONFIGS, STYLES)):
        counts = [models[config, seed, 50]["mean_completed"] for seed in SEEDS]
        for shift, count in zip(np.linspace(-.21, -.04, len(counts)), counts):
            ax.scatter(i + shift, count, color=color, marker=marker, s=12, alpha=.8)
        ax.errorbar(i + .11, statistics.mean(counts), yerr=statistics.stdev(counts), fmt="D",
                    color=color, capsize=3, markersize=3.8, elinewidth=1.15)
    ax.set(xticks=range(3), xticklabels=SHORT_LABELS, ylabel="Completed tasks per 300 s", xlim=(-.5, 2.49))
    ax.grid(axis="y", alpha=.25)
    save(fig, "final_50m_all10")

    fig, axes = plt.subplots(1, 3, figsize=(170 / 25.4, 47 / 25.4), sharex=True)
    fig.subplots_adjust(left=.065, right=.99, bottom=.31, top=.87, wspace=.31)
    for ax, metric, title in zip(axes, RATE_FIELDS, ("Robot–robot", "Shelf", "Wall")):
        for config, label, (color, marker, style) in zip(CONFIGS, SHORT_LABELS, STYLES):
            rates = [curves["median8", config, step][metric] for step in STEPS]
            ax.plot(STEPS, rates, color=color, marker=marker, linestyle=style, lw=1, ms=2.8, label=label)
        ax.set(title=title, xticks=[1, 10, 20, 30, 40, 50], ylim=(0, None))
        ax.grid(axis="y", alpha=.25)
    axes[0].set_ylabel("Contacts per completed task")
    fig.supxlabel("Training steps (millions)", y=.10, fontsize=7.4)
    fig.legend(*axes[0].get_legend_handles_labels(), loc="lower center", ncols=3, frameon=False, fontsize=7)
    save(fig, "contacts_per_task_median8")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--collect", action="store_true", help="Collect and validate original workspace logs")
    args = parser.parse_args()
    DATA.mkdir(parents=True, exist_ok=True)
    IMAGES.mkdir(parents=True, exist_ok=True)
    if args.collect:
        collect()
    curves, models, _, comparisons = analyze()
    figures(curves, models)
    print(f"Validated {len(models)} checkpoint summaries; saved {len(comparisons)} contrasts to {DATA}")
    for row in comparisons:
        if row["family"] in ("final_50m", "trajectory_auc"):
            print(f"{row['family']}: {row['comparison']} vs. {row['reference']}: "
                  f"{row['difference']:+.2f} [{row['ci95_low']:.2f}, {row['ci95_high']:.2f}], "
                  f"Holm p={row['p_holm']:.4g}")


if __name__ == "__main__":
    main()
