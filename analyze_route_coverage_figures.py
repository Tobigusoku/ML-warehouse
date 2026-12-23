"""Generate the AROB route-coverage candidate figures and descriptive comparisons."""

from argparse import ArgumentParser
from collections import defaultdict
from itertools import combinations
from pathlib import Path

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Rectangle
import numpy as np

from analyze_learning_curve import ROOT, read_json, write_csv
from run_route_coverage import CONFIGS, DEPTH, ROUTES, WIDTH, load


METHODS = tuple(config for config, _ in CONFIGS)
LABELS = ("None", "Every-step ST", "Completion-only ST")
CANDIDATES = (
    ("a_entrance1_shelf5", ("delivery", 1, 5)),
    ("b_entrance2_shelf12", ("delivery", 2, 12)),
    ("c_entrance1_shelf9", ("delivery", 1, 9)),
    ("d_shelf2_exit2", ("return", 2, 2)),
    ("e_shelf2_exit1", ("return", 2, 1)),
    ("f_shelf8_exit2", ("return", 8, 2)),
)
SEED_ROUTES = (CANDIDATES[2][1], CANDIDATES[3][1])
PAIRS = tuple(combinations(range(3), 2))
GRID_X = np.arange(WIDTH + 1) * 2
GRID_Z = np.arange(DEPTH + 1) * 2


def aggregate(records):
    groups = defaultdict(list)
    for row in records:
        groups[row["config"], row["route"]].append(row)
    counts, maps, model_rows, model_maps = {}, {}, [], {}

    def coverage(trials, completed):
        if completed == 0:
            return np.full((DEPTH, WIDTH), np.nan)
        return np.array([[sum(t["visits"][x, z] for t in trials) / completed
                          for x in range(WIDTH)] for z in range(DEPTH)])

    for key, trials in groups.items():
        config, (phase, origin, destination) = key
        counts[key] = sum(trial["completed"] for trial in trials)
        maps[key] = coverage(trials, counts[key])
        by_seed = defaultdict(list)
        for trial in trials:
            by_seed[trial["trainer_seed"]].append(trial)
        for seed, selected in sorted(by_seed.items()):
            completed = sum(trial["completed"] for trial in selected)
            image = coverage(selected, completed)
            model_maps[config, key[1], seed] = (completed, image)
            model_rows.append(dict(config=config, phase=phase, from_id=origin, to_id=destination,
                                   trainer_seed=seed, completed_tasks=completed,
                                   mean_distinct_cells=image.sum() if completed else ""))
    return counts, maps, model_rows, model_maps


def comparison_rows(counts, maps):
    rows = []
    for route in sorted(ROUTES):
        phase, origin, destination = route
        for i, j in PAIRS:
            reference, comparison = ((METHODS[k], route) for k in (i, j))
            a, b = maps[reference], maps[comparison]
            valid = counts[reference] > 0 and counts[comparison] > 0
            total = np.maximum(a, b).sum()
            rows.append(dict(phase=phase, from_id=origin, to_id=destination, reference=reference[0],
                             comparison=comparison[0], reference_completed=counts[reference],
                             comparison_completed=counts[comparison],
                             reference_mean_distinct_cells=a.sum() if valid else "",
                             comparison_mean_distinct_cells=b.sum() if valid else "",
                             difference_in_mean_distinct_cells=b.sum() - a.sum() if valid else "",
                             spatial_difference=np.abs(a - b).sum() / total if valid and total else ""))
    return rows


def route_name(route):
    phase, origin, destination = route
    if phase == "delivery":
        return f"Entrance {origin} to shelf {destination}"
    return f"Shelf {origin} to exit {destination}"


def draw_warehouse(ax, route, data, cmap, limits):
    phase, origin, destination = route
    gate, target_shelf = (origin, destination) if phase == "delivery" else (destination, origin)
    ax.set_facecolor("#f2f2f2")
    panel = ax.pcolormesh(GRID_X, GRID_Z, data, cmap=cmap, vmin=limits[0], vmax=limits[1])
    for i in range(12):
        x, z = 2.6 + 6.2 * (i // 3), 4 + 12 * (i % 3)
        ax.add_patch(Rectangle((x, z), 1.2, 8, fill=False, edgecolor="#ae3e32" if i + 1 == target_shelf else "#83898d",
                               linewidth=1 if i + 1 == target_shelf else .40))
    gate_z = 0 if gate == 1 else 40
    ax.plot([6.5, 18.5], [gate_z, gate_z], color="#ae3e32", lw=1.6, clip_on=False)
    ax.set(xlim=(0, 25), ylim=(0, 40), xticks=[], yticks=[], aspect="equal")
    for spine in ax.spines.values():
        spine.set(linewidth=.55, color="#455057")
    return panel


def save(figure, directory, name):
    path = directory / f"{name}.svg"
    figure.savefig(path, metadata={"Date": None})
    svg = path.read_text(encoding="utf-8")
    path.write_text("".join(f"{line.rstrip()}\n" for line in svg.splitlines()), encoding="utf-8", newline="\n")
    figure.savefig(directory / f"{name}.png", dpi=600)
    plt.close(figure)


def coverage_figures(directory, counts, maps):
    for name, route in CANDIDATES:
        figure, axes = plt.subplots(ncols=3, figsize=(81 / 25.4, 63 / 25.4))
        figure.subplots_adjust(left=.025, right=.975, bottom=.235, top=.82, wspace=.15)
        figure.suptitle(route_name(route), y=.975, fontsize=8.5, fontweight="bold")
        titles = (LABELS[0], "Every-step\nST", "Completion-only\nST")
        for ax, config, title in zip(axes, METHODS, titles, strict=True):
            panel = draw_warehouse(ax, route, maps[config, route], "Blues", (0, 1))
            ax.set_title(title, fontsize=6.8, pad=3)
            ax.set_xlabel(f"n = {counts[config, route]}", fontsize=7, labelpad=3)
        cax = figure.add_axes([.21, .113, .58, .023])
        bar = figure.colorbar(panel, cax=cax, orientation="horizontal", ticks=(0, .25, .5, .75, 1))
        bar.ax.set_xticklabels(("0", "25", "50", "75", "100"))
        bar.ax.tick_params(labelsize=6.6, length=2, pad=2)
        bar.set_label("Completed tasks visiting the cell (%)", fontsize=7, labelpad=2)
        save(figure, directory, name)


def paper_figure(directory, counts, maps):
    figure = plt.figure(figsize=(81 / 25.4, 114 / 25.4))
    layout = figure.add_gridspec(5, 3, left=.038, right=.962, top=.985, bottom=.135,
                                height_ratios=(.55, .58, 4, .62, 4), hspace=.15, wspace=.14)
    titles = ("None", "Every-step\nST", "Completion-only\nST")
    for column, title in enumerate(titles):
        label = figure.add_subplot(layout[0, column])
        label.set_axis_off()
        label.text(.5, .5, title, ha="center", va="center", fontsize=7, fontweight="medium")
    routes = (CANDIDATES[1][1], CANDIDATES[2][1])
    for panel_id, heading_row, map_row, route in zip(("a", "b"), (1, 3), (2, 4), routes, strict=True):
        heading = figure.add_subplot(layout[heading_row, :])
        heading.set_axis_off()
        heading.text(.5, .33 if panel_id == "a" else .18, f"({panel_id}) {route_name(route)}",
                     ha="center", va="center", fontsize=7.8, fontweight="bold")
        for column, config in enumerate(METHODS):
            ax = figure.add_subplot(layout[map_row, column])
            panel = draw_warehouse(ax, route, maps[config, route], "Blues", (0, 1))
            ax.set_xlabel(f"n = {counts[config, route]}", fontsize=7, labelpad=2)
    cax = figure.add_axes([.20, .068, .60, .017])
    bar = figure.colorbar(panel, cax=cax, orientation="horizontal", ticks=(0, .25, .5, .75, 1))
    bar.ax.set_xticklabels(("0", "25", "50", "75", "100"))
    bar.ax.tick_params(labelsize=6.6, length=2, pad=2)
    bar.set_label("Completed tasks visiting the cell (%)", fontsize=7, labelpad=2)
    save(figure, directory, "fig5_route_coverage_b_c")


def contrast_figure(directory, maps):
    figure, axes = plt.subplots(nrows=2, ncols=3, figsize=(143 / 25.4, 153 / 25.4))
    figure.subplots_adjust(left=.115, right=.985, bottom=.125, top=.92, wspace=.13, hspace=.12)
    labels = ("Every-step ST − None", "Completion-only ST − None", "Completion-only ST − Every-step ST")
    for row, route in enumerate(SEED_ROUTES):
        axes[row, 0].set_ylabel(route_name(route), fontsize=8)
        for col, (i, j) in enumerate(PAIRS):
            ax = axes[row, col]
            panel = draw_warehouse(ax, route, maps[METHODS[j], route] - maps[METHODS[i], route],
                                   "RdBu_r", (-1, 1))
            if row == 0:
                ax.set_title(labels[col].replace(" − ", "\n− "), fontsize=7.2)
    cax = figure.add_axes([.24, .065, .58, .018])
    bar = figure.colorbar(panel, cax=cax, orientation="horizontal", ticks=(-1, -.5, 0, .5, 1))
    bar.ax.set_xticklabels(("−100", "−50", "0", "+50", "+100"))
    bar.ax.tick_params(labelsize=7, length=2, pad=2)
    bar.set_label("Difference in cell visit rate (percentage points)", fontsize=8)
    save(figure, directory, "g_spatial_differences")


def route_overview(directory, maps):
    figure, axes = plt.subplots(ncols=2, figsize=(160 / 25.4, 86 / 25.4), sharey=True)
    figure.subplots_adjust(left=.085, right=.985, top=.89, bottom=.22, wspace=.19)
    markers, colors = ("^", "s"), ("#A54A00", "#0072AD")
    for ax, phase in zip(axes, ("delivery", "return"), strict=True):
        routes = sorted(r for r in ROUTES if r[0] == phase)
        for i in (1, 2):
            delta = [maps[METHODS[i], route].sum() - maps[METHODS[0], route].sum() for route in routes]
            ax.scatter(np.arange(len(routes)) + .25 * (i - 1.5), delta, marker=markers[i - 1],
                       color=colors[i - 1], s=15, label=LABELS[i])
        ax.axhline(0, color="#596066", linewidth=.75)
        ax.set_title("Entrance to shelf" if phase == "delivery" else "Shelf to exit", fontsize=8.5)
        ax.set(xlim=(-.65, len(routes) - .35), xticks=range(len(routes)),
               xticklabels=[f"{r[1]}→{r[2]}" for r in routes])
        ax.tick_params(axis="x", labelsize=5.6, labelrotation=67, length=2)
        ax.tick_params(axis="y", labelsize=7)
        ax.grid(axis="y", color="#e0e2e4", lw=.5)
        ax.spines[["top", "right"]].set_visible(False)
    axes[0].set_ylabel("Change in distinct cells per task vs. None", fontsize=8)
    figure.legend(*axes[0].get_legend_handles_labels(), loc="lower center", ncols=2, frameon=False, fontsize=7.6)
    save(figure, directory, "h_all_route_coverage")


def seed_figures(directory, model_maps):
    for letter, route in zip(("c", "d"), SEED_ROUTES, strict=True):
        for differences in (False, True):
            figure, axes = plt.subplots(nrows=3, ncols=3, figsize=(128 / 25.4, 177 / 25.4))
            figure.subplots_adjust(left=.145, right=.985, bottom=.110, top=.9, wspace=.10, hspace=.32)
            figure.suptitle(route_name(route), y=.979, fontsize=10, fontweight="bold")
            subtitle = "Within-method seed differences" if differences else "One map per training seed"
            figure.text(.56, .935, subtitle, ha="center", fontsize=8)
            for row, config in enumerate(METHODS):
                seeds = sorted(seed for method, task, seed in model_maps if method == config and task == route)
                axes[row, 0].set_ylabel(LABELS[row], fontsize=7.8)
                if differences:
                    displays = []
                    for a, b in combinations(seeds, 2):
                        count_a, map_a = model_maps[config, route, a]
                        count_b, map_b = model_maps[config, route, b]
                        displays.append((f"Seed {b} − {a}", f"n = {count_b}, {count_a}", map_b - map_a))
                else:
                    displays = [(f"Seed {seed}", f"n = {count}", image) for seed in seeds
                                for count, image in (model_maps[config, route, seed],)]
                for ax, (title, bottom, data) in zip(axes[row], displays, strict=True):
                    cmap, limits = ("RdBu_r", (-1, 1)) if differences else ("Blues", (0, 1))
                    panel = draw_warehouse(ax, route, data, cmap, limits)
                    ax.set_title(title, fontsize=7.6, pad=3)
                    ax.set_xlabel(bottom, fontsize=6.5, labelpad=2)
            cax = figure.add_axes([.29, .065, .50, .015])
            ticks = (-1, -.5, 0, .5, 1) if differences else (0, .25, .5, .75, 1)
            bar = figure.colorbar(panel, cax=cax, orientation="horizontal", ticks=ticks)
            bar.ax.set_xticklabels([f"{v * 100:+.0f}" if differences and v else f"{v * 100:.0f}" for v in ticks])
            bar.ax.tick_params(labelsize=7, length=2, pad=2)
            label = "Difference in cell visit rate (percentage points)" if differences else "Completed tasks visiting the cell (%)"
            bar.set_label(label, fontsize=7.5)
            save(figure, directory, f"{letter}_{'seed_differences' if differences else 'seed_maps'}")


def seed_comparison_rows(model_maps):
    rows = []
    for route in sorted(ROUTES):
        phase, origin, destination = route
        members = sorted((config, seed, count, image)
                         for (config, task, seed), (count, image) in model_maps.items() if task == route)
        for (a, sa, na, ma), (b, sb, nb, mb) in combinations(members, 2):
            scale = np.maximum(ma, mb).sum()
            rows.append(dict(phase=phase, from_id=origin, to_id=destination, method_a=a, seed_a=sa,
                             method_b=b, seed_b=sb, same_method=a == b,
                             completed_a=na, completed_b=nb,
                             spatial_difference=np.abs(ma - mb).sum() / scale if na and nb and scale else ""))
    return rows


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("--job", type=Path, default=ROOT / "results/routecov")
    parser.add_argument("--figures", type=Path, default=ROOT / "docs/images/route_coverage_v1")
    args = parser.parse_args()
    args.figures.mkdir(parents=True, exist_ok=True)
    records = load(args.job, read_json(args.job / "plan.json")["models"])
    counts, maps, model_rows, model_maps = aggregate(records)
    comparisons = comparison_rows(counts, maps)
    write_csv(args.job / "route_comparisons.csv", comparisons)
    write_csv(args.job / "route_seed_summary.csv", model_rows)
    write_csv(args.job / "route_seed_pair_comparisons.csv", seed_comparison_rows(model_maps))
    plt.rcParams.update({"font.family": "DejaVu Sans", "svg.hashsalt": "arob_route_coverage_v1"})
    coverage_figures(args.figures, counts, maps)
    paper_figure(args.figures, counts, maps)
    contrast_figure(args.figures, maps)
    route_overview(args.figures, maps)
    seed_figures(args.figures, model_maps)
    print(f"Saved {len(CANDIDATES) + 3} route figures, 4 seed figures and {len(comparisons)} route contrasts.")


if __name__ == "__main__":
    main()
