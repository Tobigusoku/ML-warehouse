"""Evaluate and visualize completed-route coverage at 50M in an isolated Unity project."""

from __future__ import annotations

import argparse
from collections import defaultdict
import csv
from datetime import datetime
import hashlib
import json
from pathlib import Path
import shutil
import statistics
import subprocess

from analyze_learning_curve import ROOT, read_json, require, write_csv
from run_inference import modification_time, notify_discord, unity_editor


CONFIGS = (
    ("None_v4", "No pheromone"),
    ("STseparated_step_evap001", "Every-step ST"),
    ("STseparated_successRoute_v3", "Completion-only ST"),
)
EXAMPLES = (("delivery", 1, 5), ("return", 2, 1))
WIDTH, DEPTH = 13, 20
ROUTES = (
    {("delivery", gate, shelf) for gate in (1, 2) for shelf in range(1, 13)}
    | {("return", shelf, gate) for shelf in range(1, 13) for gate in (1, 2)}
)


def read_csv(path: Path) -> list[dict]:
    with path.open(newline="", encoding="utf-8-sig") as handle:
        return list(csv.DictReader(handle))


def prepare(job: Path) -> list[dict]:
    evaluation = ROOT / "docs/experiments/data/evap001_comparison"
    by_seed = {(row["config"], int(row["trainer_seed"])): row for row in read_csv(evaluation / "trials.csv")
               if row["milestone_million"] == "50" and row["trial_seed"] == "1"}
    selections = read_csv(evaluation / "seed_selection.csv")
    plan = []
    for config, label in CONFIGS:
        scores = {int(row["trainer_seed"]): float(row["completed_50m"])
                  for row in selections if row["config"] == config}
        require(set(scores) == set(range(1, 11)), f"50M scores missing for {config}")
        median = statistics.median(scores.values())
        nearest = sorted(scores, key=lambda seed: (round(abs(scores[seed] - median), 9), seed))[:3]
        for seed in nearest:
            row = by_seed[config, seed]
            run, step = row["run_id"], int(row["actual_step"])
            source = ROOT / "results" / config / run
            onnx = source / "WarehouseRobot" / f"WarehouseRobot-{step}.onnx"
            require(abs(step - 50_000_000) <= 500_000, f"Checkpoint not near 50M: {onnx}")
            provenance = read_json(source / "unity_experiment.json")
            require(provenance["presetId"] == config and int(provenance["trainerSeed"]) == seed
                    and provenance["environmentPresetId"] == "Small_2Gate_12Shelves", f"Provenance mismatch: {run}")
            plan.append(dict(config=config, label=label, trainer_seed=seed, model=run, actual_step=step,
                             prior_completed_50m=scores[seed], median_50m=median,
                             onnx_sha256=hashlib.sha256(onnx.read_bytes()).hexdigest(),
                             preset_hash=provenance["presetContentHash"],
                             environment_hash=provenance["environmentPresetContentHash"]))
    require(len({row["environment_hash"] for row in plan}) == 1, "Models used different environment presets")

    project = job / "UnityProject"
    shutil.copytree(ROOT / "Assets", project / "Assets", ignore=shutil.ignore_patterns("Models"), dirs_exist_ok=True)
    for directory in ("Packages", "ProjectSettings"):
        shutil.copytree(ROOT / directory, project / directory, dirs_exist_ok=True)
    cache = ROOT / "results/evap001_eval_v1/UnityProject/Library/PackageCache"
    if cache.is_dir():
        shutil.copytree(cache, project / "Library/PackageCache", dirs_exist_ok=True)
    models = project / "Assets/Models"
    models.mkdir(exist_ok=True)
    shutil.copy2(ROOT / "Assets/Models.meta", project / "Assets")
    for index, row in enumerate(plan):
        config, run, step = row["config"], row["model"], row["actual_step"]
        source = ROOT / "results" / config / run
        shutil.copy2(source / "WarehouseRobot" / f"WarehouseRobot-{step}.onnx", models / f"{run}.onnx")
        destinations = [job]
        if index % 3 == 0:
            destinations.append(job / "smoke")
        for output in destinations:
            folder = output / config / run
            folder.mkdir(parents=True, exist_ok=True)
            shutil.copy2(source / "unity_experiment.json", folder)
    (job / "plan.json").write_text(json.dumps({"models": plan}, indent=2) + "\n", encoding="utf-8")
    for config, label in CONFIGS:
        seeds = [row["trainer_seed"] for row in plan if row["config"] == config]
        print(f"{label}: training seeds {seeds}", flush=True)
    return plan


def run_unity(job: Path, smoke: bool) -> None:
    project = job / "UnityProject"
    output = job / "smoke" if smoke else job
    method = "RunSmoke" if smoke else "Run"
    log = job / f"{method.lower()}_{datetime.now():%Y%m%d_%H%M%S}.log"
    completion = output / "completed.txt"
    before = modification_time(completion)
    print(f"{method}: {log}", flush=True)
    command = [str(unity_editor(project)), "-batchmode", "-nographics", "-projectPath", str(project),
               "-executeMethod", f"WarehouseRouteCoverageJob.{method}", "-logFile", str(log)]
    subprocess.run(command, cwd=project, check=True, timeout=600 if smoke else 4 * 60 * 60)
    require(modification_time(completion) is not None and modification_time(completion) != before,
            f"No fresh completion marker: {log}")


def load(job: Path, plan: list[dict], smoke: bool = False) -> list[dict]:
    output = job / "smoke" if smoke else job
    result = []
    for model in plan[::3] if smoke else plan:
        config, name = model["config"], model["model"]
        folder = output / config / name
        meta = read_json(folder / "test_experiment.json")
        require(meta["modelName"] == name and meta["trainingRunId"] == name and meta["matchesTrainingConfig"]
                and meta["appliedPresetId"] == config and meta["appliedPresetContentHash"] == model["preset_hash"]
                and meta["appliedEnvironmentPresetContentHash"] == model["environment_hash"]
                and meta["effectiveAgentCount"] == 16 and meta["environmentInstanceCount"] == 1
                and meta["deterministicInference"] and not meta["pheromoneObservationsMasked"],
                f"Incompatible evaluation settings: {folder}")
        trials = read_csv(folder / "logTest.csv")
        require(len(trials) == (1 if smoke else 3), f"Unexpected trial count: {folder}")
        for seed, trial in enumerate(trials, start=1):
            require(trial["model"] == name and int(trial["trial_seed"]) == seed
                    and trial["stop_reason"] == "simulation_duration_target"
                    and abs(float(trial["simulation_seconds"]) - (30 if smoke else 300)) < .01,
                    f"Incomplete or mismatched trial: {folder}/{seed}")
            rows = read_csv(folder / f"route_coverage_trial_{seed:02d}.csv")
            rows_by_route = defaultdict(list)
            for row in rows:
                route = (row["phase"], int(row["from_id"]), int(row["to_id"]))
                rows_by_route[route].append(row)
            require(set(rows_by_route) == ROUTES, f"Route set mismatch: {folder}/{seed}")
            totals = defaultdict(int)
            for route, rows in rows_by_route.items():
                counts = {int(row["completed_tasks"]) for row in rows}
                require(len(counts) == 1, f"Inconsistent denominator: {folder}/{seed}/{route}")
                count = counts.pop()
                visits = {(int(row["cell_x"]), int(row["cell_z"])): int(row["visits"]) for row in rows}
                require(len(rows) == len(visits) == WIDTH * DEPTH
                        and set(visits) == {(x, z) for x in range(WIDTH) for z in range(DEPTH)}
                        and all(0 <= n <= count for n in visits.values()),
                        f"Invalid cell records: {folder}/{seed}/{route}")
                totals[route[0]] += count
                result.append(dict(config=config, trainer_seed=model["trainer_seed"], trial_seed=seed,
                                   route=route, completed=count, visits=visits))
            require(totals["delivery"] == totals["return"] == int(trial["completed_tasks"]),
                    f"Coverage totals do not match completed tasks: {folder}/{seed}")
    return result


def summarize(job: Path, records: list[dict]) -> None:
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib.patches import Rectangle
    import numpy as np

    figures = job / "figures"
    figures.mkdir(exist_ok=True)
    rates = {}
    summary = []
    for config, _ in CONFIGS:
        for route in sorted(ROUTES):
            group = [row for row in records if row["route"] == route and row["config"] == config]
            completed = sum(row["completed"] for row in group)
            image = np.full((DEPTH, WIDTH), np.nan)
            for x in range(WIDTH):
                for z in range(DEPTH):
                    visited = sum(row["visits"][x, z] for row in group)
                    models = len({row["trainer_seed"] for row in group if row["visits"][x, z] > 0})
                    rate = visited / completed if completed else ""
                    if completed:
                        image[z, x] = rate
                    summary.append(dict(config=config, phase=route[0], from_id=route[1], to_id=route[2],
                                        completed_tasks=completed, cell_x=x, cell_z=z, tasks_visiting_cell=visited,
                                        fraction_of_completed_tasks=rate, models_visiting_cell=models))
            rates[config, route] = (image, completed)
    write_csv(job / "coverage_by_route.csv", summary)

    cmap = plt.get_cmap("Blues").copy()
    cmap.set_bad("#f0f0f0")
    fig, axes = plt.subplots(2, 3, figsize=(138 / 25.4, 143 / 25.4))
    fig.subplots_adjust(left=.08, right=.98, bottom=.13, top=.925, wspace=.17, hspace=.22)
    for i, route in enumerate(EXAMPLES):
        phase, start, end = route
        gate, shelf = (start, end) if phase == "delivery" else (end, start)
        title = f"Entrance {gate} to shelf {shelf}" if phase == "delivery" else f"Shelf {shelf} to exit {gate}"
        axes[i, 0].set_ylabel(title, fontsize=8)
        for j, (config, label) in enumerate(CONFIGS):
            ax = axes[i, j]
            image, completed = rates[config, route]
            panel = ax.imshow(image, origin="lower", extent=(0, 26, 0, 40), interpolation="nearest",
                              cmap=cmap, vmin=0, vmax=1)
            for shelf_index in range(12):
                x, z = 2.6 + 6.2 * (shelf_index // 3), 4 + 12 * (shelf_index % 3)
                highlight = shelf_index + 1 == shelf
                ax.add_patch(Rectangle((x, z), 1.2, 8, facecolor="none", alpha=.85,
                                       edgecolor="#b43b37" if highlight else "#646b71",
                                       linewidth=1.15 if highlight else .45))
            boundary = 0 if gate == 1 else 40
            ax.plot([6.5, 18.5], [boundary, boundary], color="#b43b37", lw=1.8, clip_on=False)
            ax.set(xlim=(0, 25), ylim=(0, 40), xticks=[], yticks=[])
            if i == 0:
                ax.set_title(label, fontsize=8.5)
            ax.set_xlabel(f"{completed} completed tasks", fontsize=7.4, labelpad=2)
    cax = fig.add_axes([.28, .065, .44, .016])
    bar = fig.colorbar(panel, cax=cax, orientation="horizontal", ticks=[0,.25,.5,.75,1])
    bar.ax.set_xticklabels(["0%", "25%", "50%", "75%", "100%"], fontsize=7)
    bar.set_label("Completed tasks visiting the cell", fontsize=8)
    plt.rcParams["svg.hashsalt"] = "warehouse_completed_route_coverage"
    fig.savefig(figures / "three_method_route_coverage.png", dpi=600)
    fig.savefig(figures / "three_method_route_coverage.svg", metadata={"Date": None})
    plt.close(fig)
    (job / "analysis_complete.txt").write_text(
        "27 trials validated. Cell coverage exported for all 48 routes.\n"
        "Figure: figures/three_method_route_coverage.png\n", encoding="utf-8")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("job_dir", nargs="?", type=Path, default=ROOT / "results" / "routecov")
    parser.add_argument("--prepare-only", action="store_true")
    parser.add_argument("--summarize-only", action="store_true")
    args = parser.parse_args()
    job = args.job_dir.resolve()
    plan_path = job / "plan.json"
    plan = read_json(plan_path)["models"] if plan_path.exists() else prepare(job)
    if args.prepare_only:
        return 0
    if args.summarize_only:
        summarize(job, load(job, plan))
        return 0
    try:
        if not (job / "smoke_validated.txt").exists():
            run_unity(job, smoke=True)
            smoke = load(job, plan, smoke=True)
            require(all(any(row["completed"] for row in smoke if row["config"] == config)
                        for config, _ in CONFIGS), "At least one smoke-trial policy completed no routes")
            (job / "smoke_validated.txt").write_text("One 30s trial per method; route denominators match completed tasks.\n")
            print("Smoke check passed; launching 27 trials.", flush=True)
        run_unity(job, smoke=False)
        summarize(job, load(job, plan))
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        print(error, flush=True)
        notify_discord(Path.home() / "rl-discord-bot/.env", "50M経路比較", f"推論または集計が停止しました。ログ {job.name}/job.log", False)
        return 1
    print("27 trials and figures are ready.", flush=True)
    notify_discord(Path.home() / "rl-discord-bot/.env", "50M経路比較", "全27試行と比較図の出力が完了しました。", True)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
