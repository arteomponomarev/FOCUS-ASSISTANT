"""Local append-only OULAD run history and validation-only permutation importance."""
import argparse
from datetime import datetime, timezone
import hashlib
import importlib.metadata
import json
from pathlib import Path
import platform
import shutil
import subprocess
import uuid

from sklearn.inspection import permutation_importance
from sklearn.metrics import f1_score, make_scorer

from infer import FEATURES
from train import SEED, run, write_json

HERE = Path(__file__).resolve().parent
EXPERIMENT = "oulad-early-vle-v1"
SOURCE = ("train.py", "infer.py", "experiment.py", "requirements.txt")


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def environment():
    packages = [line.split("==")[0] for line in (HERE / "requirements.txt").read_text().splitlines()]
    return {"os": platform.platform(), "python": platform.python_version(),
            "dependencies": {name: importlib.metadata.version(name) for name in packages}}


def importance(model, x, y):
    score = make_scorer(f1_score, average="macro", zero_division=0)
    result = permutation_importance(model, x, y, scoring=score, n_repeats=30, random_state=SEED)
    values = [{"feature": name, "mean_drop": float(mean), "std": float(std), "drops": raw.tolist()}
              for name, mean, std, raw in zip(FEATURES, result.importances_mean,
                                               result.importances_std, result.importances, strict=True)]
    return {"partition": "validation", "rows": len(y), "repeats": 30, "seed": SEED,
            "metric": "macro_f1", "baseline": score(model, x, y),
            "features": sorted(values, key=lambda row: -row["mean_drop"])}


def track(archive, root):
    identifier = uuid.uuid4().hex
    directory = root / EXPERIMENT / identifier
    directory.mkdir(parents=True)
    for name in SOURCE:
        shutil.copyfile(HERE / name, directory / name)
    revision = subprocess.run(["git", "rev-parse", "HEAD"], cwd=HERE, capture_output=True, text=True)
    started = datetime.now(timezone.utc).isoformat()
    model, x, y = run(archive, directory)
    write_json(directory / "importance.json", importance(model, x, y))
    metrics = json.loads((directory / "metrics.json").read_text())
    metadata = {
        "experiment_id": EXPERIMENT, "run_id": identifier, "started_utc": started,
        "finished_utc": datetime.now(timezone.utc).isoformat(), "base_commit": revision.stdout.strip() or None,
        "source_sha256": {name: digest(directory / name) for name in SOURCE},
        "data_sha256": metrics["archive_sha256"], "seed": SEED,
        "split": {"group": "id_student", "test_fraction": .15, "validation_of_development": .176470588,
                  "seeds": [SEED, SEED + 1], "partitions": metrics["splits"]},
        "features": list(FEATURES), "days": [0, 13],
        "preprocessing": {"logistic": ["log1p", "train-only StandardScaler"], "tree": "raw counts"},
        "candidates": {"dummy": "most_frequent", "logistic": {"C": 1, "max_iter": 500},
                       "tree": {"max_depth": 5, "min_samples_leaf": 100}},
        "selection": "validation macro F1, threshold 0.5", "selected": metrics["selected"],
        "metrics": metrics["models"], "environment": environment(),
        "artifacts": {name: digest(directory / name) for name in ("model.json", "metrics.json", "importance.json")},
    }
    # Publish the receipt last so an interrupted run never looks complete.
    write_json(directory / "run.tmp", metadata)
    (directory / "run.tmp").rename(directory / "run.json")
    return directory


def history(root):
    runs = []
    for path in (root / EXPERIMENT).glob("*/run.json"):
        row = json.loads(path.read_text())
        for name, checksum in (row["artifacts"] | row["source_sha256"]).items():
            if digest(path.parent / name) != checksum:
                raise ValueError("Artifact checksum mismatch for " + row["run_id"])
        scores = row["metrics"][row["selected"]]
        runs.append((row["started_utc"], row["run_id"], row["selected"],
                     scores["validation"]["macro_f1"], scores["test"]["macro_f1"]))
    return sorted(runs)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", nargs="?", type=Path)
    parser.add_argument("--root", type=Path, default=Path("artifacts/ml-runs"))
    args = parser.parse_args()
    if args.archive:
        print(track(args.archive, args.root))
    print("UTC | run | model | validation macro F1 | test macro F1")
    for row in history(args.root):
        print(*row, sep=" | ")
