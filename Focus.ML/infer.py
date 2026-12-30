"""Predict OULAD course outcome from day 0–13 VLE counts. Uses only JSON."""

import argparse
import json
import math
import sys
from pathlib import Path

FEATURES = ("total_clicks", "active_days", "distinct_sites", "last_day_gap", "second_week_clicks")
MODEL = Path(__file__).with_name("model.json")


def vector(payload):
    if not isinstance(payload, dict) or set(payload) != set(FEATURES):
        raise ValueError("An object containing exactly the five documented features is required.")
    values = [payload[name] for name in FEATURES]
    if any(type(value) is not int or not 0 <= value <= 2**31 - 1 for value in values):
        raise ValueError("All features must be nonnegative bounded integers.")
    clicks, days, sites, gap, later = values
    if (days > 14 or sites > clicks or later > clicks or days > clicks
            or (clicks == 0 and (days != 0 or sites != 0 or gap != 14))
            or (clicks > 0 and (days == 0 or sites == 0 or gap > 14 - days))
            or ((later > 0) != (gap < 7))):
        raise ValueError("The counts and recency are inconsistent with a 14-day window.")
    return values


def probability(model, values):
    if model["features"] != list(FEATURES) or model["version"] != 1:
        raise ValueError("Unsupported model schema.")
    if model["kind"] == "logistic":
        score = model["intercept"] + sum(
            weight * (math.log1p(value) - mean) / scale
            for value, weight, mean, scale in zip(values, model["weights"], model["mean"], model["scale"], strict=True)
        )
        return 1 / (1 + math.exp(-max(-700, min(700, score))))
    if model["kind"] == "tree":
        at = 0
        for _ in model["nodes"]:
            feature, threshold, left, right, prediction = model["nodes"][at]
            if left == right == -1:
                return prediction
            at = left if values[feature] <= threshold else right
    raise ValueError("Unsupported model representation.")


def predict(model, payload):
    p = probability(model, vector(payload))
    return {"target": "pass_or_distinction", "prediction": int(p >= 0.5), "probability": p}


def load_model(path=MODEL):
    return json.loads(path.read_text(encoding="utf-8"))


def predict_file(path, payload):
    """Single-request path used by the CLI."""
    return predict(load_model(path), payload)


def audit_event(accepted):
    # Log the schema and outcome only. No submitted values, predictions or identifiers.
    event = {"event": "oulad_inference", "schema_version": 1,
             "input": "five_counts" if accepted else "rejected",
             "output": "pass_or_distinction" if accepted else "none"}
    print(json.dumps(event), file=sys.stderr)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--model", default=MODEL, type=Path)
    parser.add_argument("--audit", action="store_true", help="Log only the input and output schemas to stderr.")
    args = parser.parse_args()
    try:
        request = sys.stdin.read(4097)
        if len(request) > 4096:
            raise ValueError("Request too large.")
        print(json.dumps(predict_file(args.model, json.loads(request)), allow_nan=False))
    except (OSError, ValueError, TypeError, KeyError, IndexError, ZeroDivisionError):
        if args.audit:
            audit_event(False)
        parser.exit(2, "Invalid request or unsupported model. See the documented five-feature schema.\n")
    if args.audit:
        audit_event(True)


if __name__ == "__main__":
    main()
