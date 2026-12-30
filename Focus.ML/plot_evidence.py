"""Render the two experiment figures from saved measurements."""
import argparse
import json
from pathlib import Path

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt


def render(directory):
    importance = json.loads((directory / "importance.json").read_text())
    features = importance["features"][::-1]
    figure, axis = plt.subplots(figsize=(8, 3.8), layout="constrained")
    axis.barh([f["feature"] for f in features], [f["mean_drop"] for f in features],
              xerr=[f["std"] for f in features], color="#5b43c7", capsize=3)
    axis.axvline(0, color="#231d35", linewidth=.7)
    axis.set(title="OULAD · permutation importance on validation",
             xlabel="Decrease in macro F1 (mean ± 1 SD, 30 permutations)")
    figure.savefig(directory / "importance.png", dpi=180)
    plt.close(figure)

    result = json.loads((directory / "latency.json").read_text())["summary"]
    rows = [result["load_and_predict"], result["reuse_model"]]
    figure, axis = plt.subplots(figsize=(7, 3.8), layout="constrained")
    for pos, (key, label) in enumerate([("median_us", "Median"), ("p95_us", "p95")]):
        bars = axis.bar([pos, pos + 3], [row[key] for row in rows], label=label,
                        color=["#5b43c7", "#227e7e"][pos])
        axis.bar_label(bars, fmt="%.1f", padding=3)
    axis.set_xticks([.5, 3.5], ["Load JSON + predict", "Reuse model"])
    axis.set(title="Single request · 1,000 paired measurements", ylabel="Microseconds")
    axis.set_ylim(0, max(row["p95_us"] for row in rows) * 1.25)
    axis.legend(frameon=False)
    figure.savefig(directory / "latency.png", dpi=180)
    plt.close(figure)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    render(parser.parse_args().directory)
