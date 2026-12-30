"""Build a participant-disjoint OULAD baseline and export the selected JSON model."""

import argparse
import hashlib
import json
from pathlib import Path
from zipfile import ZipFile

import numpy as np
import pandas as pd
from sklearn.dummy import DummyClassifier
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import accuracy_score, confusion_matrix, precision_recall_fscore_support, roc_auc_score
from sklearn.model_selection import GroupShuffleSplit
from sklearn.pipeline import make_pipeline
from sklearn.preprocessing import FunctionTransformer, StandardScaler
from sklearn.tree import DecisionTreeClassifier

from infer import FEATURES, probability

KEY = ["code_module", "code_presentation", "id_student"]
LABELS = {"Fail": 0, "Withdrawn": 0, "Pass": 1, "Distinction": 1}
SEED = 20261203


def load(archive):
    with ZipFile(archive) as source:
        info = pd.read_csv(source.open("studentInfo.csv"), usecols=KEY + ["final_result"])
        date_columns = ["date_registration", "date_unregistration"]
        dates = pd.read_csv(source.open("studentRegistration.csv"), usecols=KEY + date_columns, na_values=["?"])
        for field in date_columns:
            dates[field] = pd.to_numeric(dates[field], errors="raise").astype("Int64")
        if info[KEY].isna().any().any() or not info.final_result.isin(LABELS).all():
            raise ValueError("The enrollment keys or outcome labels are invalid.")
        joined = info.merge(dates, on=KEY, how="left", validate="one_to_one", indicator=True)
        if not joined["_merge"].eq("both").all():
            raise ValueError("Some outcome records have no matching enrollment record.")
        eligible = joined.date_registration.le(0).fillna(False) & (
            joined.date_unregistration.isna() | joined.date_unregistration.ge(14))
        cohort = joined.loc[eligible, KEY + ["final_result"]]
        total_rows = 0
        pieces = []
        columns = KEY + ["date", "id_site", "sum_click"]
        for chunk in pd.read_csv(source.open("studentVle.csv"), usecols=columns, chunksize=300_000):
            total_rows += len(chunk)
            early = chunk.loc[chunk.date.between(0, 13)]
            if early[columns].isna().any().any() or early.sum_click.lt(0).any():
                raise ValueError("The observation window contains invalid interaction records.")
            pieces.append(early.loc[early.sum_click.gt(0)].merge(cohort[KEY], on=KEY, validate="many_to_one"))

    events = pd.concat(pieces, ignore_index=True)
    events["second_week"] = events.sum_click.where(events.date.ge(7), 0)
    summary = events.groupby(KEY).agg(
        total_clicks=("sum_click", "sum"),
        active_days=("date", "nunique"),
        distinct_sites=("id_site", "nunique"),
        latest=("date", "max"),
        second_week_clicks=("second_week", "sum"),
    )
    data = cohort.join(summary, on=KEY)
    counts = data.assign(last_day_gap=13 - data.latest.fillna(-1))[list(FEATURES)].fillna(0).astype("int64")
    stats = {
        "source_enrollments": len(info),
        "source_interaction_rows": total_rows,
        "enrollments": len(cohort),
        "unique_participants": int(cohort.id_student.nunique()),
        "missing_registration_dates": int(joined.date_registration.isna().sum()),
        "retained_early_interaction_rows": len(events),
        "enrollments_without_early_clicks": int(counts.total_clicks.eq(0).sum()),
        "outcomes": {label: int(n) for label, n in cohort.final_result.value_counts().items()},
    }
    return counts.to_numpy(), cohort.final_result.map(LABELS).to_numpy(), cohort.id_student.to_numpy(), stats


def partition(groups):
    develop, test = next(GroupShuffleSplit(n_splits=1, test_size=0.15, random_state=SEED).split(groups, groups=groups))
    fit, validate = next(GroupShuffleSplit(n_splits=1, test_size=0.176470588, random_state=SEED + 1)
                         .split(develop, groups=groups[develop]))
    return develop[fit], develop[validate], test


def metrics(model, x, y):
    p = model.predict_proba(x)[:, 1]
    labels = (p >= 0.5).astype(int)
    precision, recall, f1, _ = precision_recall_fscore_support(y, labels, labels=[0, 1], zero_division=0)
    return {
        "accuracy": float(accuracy_score(y, labels)),
        "roc_auc": float(roc_auc_score(y, p)),
        "macro_f1": float(f1.mean()),
        "precision_by_class": precision.tolist(),
        "recall_by_class": recall.tolist(),
        "f1_by_class": f1.tolist(),
        "confusion_matrix": confusion_matrix(y, labels, labels=[0, 1]).tolist(),
    }


def export(name, classifier):
    result = {"version": 1, "features": list(FEATURES)}
    if name == "logistic":
        _, scaler, model = classifier.steps
        return result | {"kind": name, "mean": scaler[1].mean_.tolist(), "scale": scaler[1].scale_.tolist(),
                         "intercept": float(model[1].intercept_[0]), "weights": model[1].coef_[0].tolist()}

    tree = classifier.tree_
    nodes = [
        [int(tree.feature[i]), float(tree.threshold[i]), int(tree.children_left[i]), int(tree.children_right[i]),
         float(tree.value[i, 0, 1] / tree.value[i, 0].sum())]
        for i in range(tree.node_count)
    ]
    return result | {"kind": name, "nodes": nodes}


def write_json(path, content):
    path.write_text(json.dumps(content, indent=2, allow_nan=False) + "\n", encoding="utf-8", newline="\n")


def run(archive, output):
    x, y, groups, stats = load(archive)
    train, validation, test = partition(groups)
    partitions = [set(groups[indices]) for indices in (train, validation, test)]
    if any(left & right for i, left in enumerate(partitions) for right in partitions[i + 1:]):
        raise ValueError("Participant leakage between partitions.")
    models = {
        "dummy": DummyClassifier(strategy="most_frequent"),
        "logistic": make_pipeline(FunctionTransformer(np.log1p), StandardScaler(),
                                  LogisticRegression(C=1, max_iter=500, random_state=SEED)),
        "tree": DecisionTreeClassifier(max_depth=5, min_samples_leaf=100, random_state=SEED),
    }
    scores = {}
    for name, model in models.items():
        model.fit(x[train], y[train])
        scores[name] = {"validation": metrics(model, x[validation], y[validation])}
    chosen = max(("logistic", "tree"), key=lambda name: scores[name]["validation"]["macro_f1"])
    for name, model in models.items():
        scores[name]["test"] = metrics(model, x[test], y[test])
    model = export(chosen, models[chosen])
    expected = models[chosen].predict_proba(x[test])[:, 1]
    actual = [probability(model, row.tolist()) for row in x[test]]
    np.testing.assert_allclose(actual, expected, rtol=1e-10, atol=1e-12)
    with archive.open("rb") as source:
        digest = hashlib.file_digest(source, "sha256").hexdigest()
    splits = {
        name: {"rows": len(ids), "participants": int(np.unique(groups[ids]).size),
               "targets": np.bincount(y[ids], minlength=2).tolist()}
        for name, ids in zip(("train", "validation", "test"), (train, validation, test), strict=True)
    }
    output.mkdir(parents=True, exist_ok=True)
    write_json(output / "model.json", model)
    write_json(output / "metrics.json", {"archive_sha256": digest, "seed": SEED, "dataset": stats,
                                        "splits": splits, "selected": chosen, "models": scores})
    print(f"Trained at {len(train)} enrollments. Selected {chosen} on validation macro F1. "
          f"Held-out macro F1 {scores[chosen]['test']['macro_f1']:.4f}. "
          f"Checked inference parity on {len(test)} held-out predictions.")
    return models[chosen], x[validation], y[validation]


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("--output", type=Path, default=Path(__file__).parent)
    args = parser.parse_args()
    run(args.archive, args.output)
