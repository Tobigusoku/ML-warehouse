"""Copy completed learning-curve ONNX checkpoints into per-run Unity asset folders.

The ML-Agents results (including .pt files and training_status.json) stay untouched.
"""

from __future__ import annotations

import argparse
import filecmp
import json
import shutil
from pathlib import Path

from tr import ROOT, batch_run_id, read_settings, read_trainer_seeds, rel_path


def planned_copies(settings_path: Path) -> list[tuple[Path, Path]]:
    settings = read_settings(settings_path)
    config_ids = [part.strip() for part in settings["experiment_ids"].split(",") if part.strip()]
    seeds = read_trainer_seeds(settings, int(settings["runs"]))
    behavior = settings.get("behavior", "WarehouseRobot")
    results_root = rel_path(settings.get("results", "results"))
    models_root = rel_path(settings.get("models", "Assets/Models"))
    copies: list[tuple[Path, Path]] = []

    for config_id in config_ids:
        for seed in seeds:
            run_id = batch_run_id(
                settings.get("prefix", "wh_"), config_id, seed,
                int(settings.get("digits", "2")), settings.get("number_separator", "_"),
            )
            run_dir = results_root / config_id / run_id
            status_path = run_dir / "run_logs" / "training_status.json"
            status = json.loads(status_path.read_text(encoding="utf-8-sig"))[behavior]
            checkpoints = status["checkpoints"]
            if not checkpoints:
                raise ValueError(f"no checkpoints recorded: {run_dir}")
            checkpoint_dir = (run_dir / behavior).resolve()
            for checkpoint in checkpoints:
                source = Path(checkpoint["file_path"]).resolve()
                if source.parent != checkpoint_dir or source.suffix.lower() != ".onnx":
                    raise ValueError(f"unexpected checkpoint path: {source}")
                if not source.is_file():
                    raise FileNotFoundError(source)
                step = int(checkpoint["steps"])
                destination = models_root / run_id / f"{run_id}_step_{step:09d}.onnx"
                if destination.exists() and not filecmp.cmp(source, destination, shallow=False):
                    raise FileExistsError(f"existing model differs from checkpoint: {destination}")
                copies.append((source, destination))

    if len({destination for _, destination in copies}) != len(copies):
        raise ValueError("duplicate checkpoint output names")
    return copies


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--settings", type=Path, default=ROOT / "tr_learning_curve.txt")
    parser.add_argument("--dry-run", action="store_true")
    args = parser.parse_args()

    copies = planned_copies(rel_path(str(args.settings)))
    per_run: dict[str, int] = {}
    for source, destination in copies:
        per_run[destination.parent.name] = per_run.get(destination.parent.name, 0) + 1
        if not args.dry_run and not destination.exists():
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(source, destination)
    for run_id, count in per_run.items():
        print(f"{run_id}: {count} ONNX checkpoints")
    print(f"{'Would export' if args.dry_run else 'Exported'} {len(copies)} checkpoints")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
