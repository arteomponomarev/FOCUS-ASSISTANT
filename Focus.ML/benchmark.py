"""Compare single-request inference with a model reused in the same process."""
import argparse
import json
import os
from pathlib import Path
import platform
import statistics
import subprocess
import sys
import time

from infer import MODEL, load_model, predict, predict_file
from experiment import digest, environment
from train import write_json


def sample(operation):
    begin = time.perf_counter_ns()
    result = operation()
    return result, time.perf_counter_ns() - begin


def describe(samples):
    return {"median_us": statistics.median(samples) / 1000,
            "p95_us": statistics.quantiles(samples, n=100, method="inclusive")[94] / 1000,
            "stdev_us": statistics.stdev(samples) / 1000}


def benchmark(path, payload, warmup=30, repeats=1000):
    model, load_time = sample(lambda: load_model(path))
    reference, first = sample(lambda: predict(model, payload))
    baseline = lambda: predict_file(path, payload)
    reused = lambda: predict(model, payload)
    operations = {"load_and_predict": baseline, "reuse_model": reused}
    timings = {key: [] for key in operations}
    for i in range(warmup + repeats):
        order = list(operations)
        if i % 2:
            order.reverse()
        for key in order:
            value, elapsed = sample(operations[key])
            if value != reference:
                raise ValueError("Prediction changed")
            if i >= warmup:
                timings[key].append(elapsed)
    load_only = [sample(lambda: load_model(path))[1] for _ in range(repeats)]
    timings["load_only"] = load_only
    return {"first_load_ns": load_time, "first_inference_ns": first,
            "warmup": warmup, "repeats": repeats, "batch_size": 1,
            "prediction": reference, "raw_ns": timings,
            "summary": {key: describe(values) for key, values in timings.items()}}


def cold_cli(path, payload):
    def invoke():
        return subprocess.run([sys.executable, "-B", str(MODEL.with_name("infer.py")), "--model", str(path)],
                              input=json.dumps(payload), capture_output=True, text=True, check=True)
    samples = []
    for _ in range(20):
        result, elapsed = sample(invoke)
        if json.loads(result.stdout) != predict_file(path, payload):
            raise ValueError("CLI parity failure")
        samples.append(elapsed)
    return {"raw_ns": samples, "summary": describe(samples)}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--model", type=Path, default=MODEL)
    args = parser.parse_args()
    example = MODEL.with_name("example.json")
    payload = json.loads(example.read_text())
    output = benchmark(args.model, payload)
    output["cold_cli"] = cold_cli(args.model, payload)
    output["environment"] = environment() | {"processor": platform.processor(),
        "logical_cpu_count": os.cpu_count(), "machine": platform.machine()}
    output["model_sha256"] = digest(args.model)
    output["input_sha256"] = digest(example)
    output["input"] = "example.json"
    args.output.parent.mkdir(exist_ok=True, parents=True)
    write_json(args.output, output)
    print(output["summary"], output["cold_cli"]["summary"])
