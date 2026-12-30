import json
from pathlib import Path
import subprocess
import sys
import unittest

import numpy as np

from infer import MODEL, load_model, predict, predict_file, vector
from benchmark import benchmark
from experiment import importance
from sklearn.linear_model import LogisticRegression
from train import partition

HERE = Path(__file__).parent
EXAMPLE = json.loads((HERE / "example.json").read_text(encoding="utf-8"))


class ModelTests(unittest.TestCase):
    def test_reused_model_matches_single_request_and_timed_paths(self):
        model = load_model()
        for payload in (EXAMPLE, dict.fromkeys(EXAMPLE, 0) | {"last_day_gap": 14}):
            self.assertEqual(predict(model, payload), predict_file(MODEL, payload))
        result = benchmark(MODEL, EXAMPLE, warmup=2, repeats=5)
        self.assertEqual(result["prediction"], predict(model, EXAMPLE))
        self.assertTrue(all(len(values) == 5 for values in result["raw_ns"].values()))

    def test_permutation_is_reproducible_on_validation_input(self):
        x = np.arange(500).reshape(100, 5)
        y = np.arange(100) > 49
        model = LogisticRegression().fit(x[:80], y[:80])
        result = importance(model, x[80:], y[80:])
        self.assertEqual(result, importance(model, x[80:], y[80:]))
        self.assertEqual(result["rows"], 20)
        self.assertEqual(len(result["features"]), 5)
        self.assertTrue(all(len(row["drops"]) == 30 for row in result["features"]))

    def test_participant_ids_do_not_cross_partitions(self):
        groups = np.repeat(np.arange(100), 4)
        partitions = partition(groups)
        self.assertEqual(len(set(np.concatenate(partitions))), len(groups))
        left, middle, right = (set(groups[part]) for part in partitions)
        self.assertTrue(left.isdisjoint(middle))
        self.assertTrue(left.isdisjoint(right))
        self.assertTrue(middle.isdisjoint(right))
        for draft, regenerated in zip(partitions, partition(groups), strict=True):
            np.testing.assert_array_equal(draft, regenerated)

    def test_cli_returns_the_exported_model_prediction(self):
        result = subprocess.run([sys.executable, "-B", str(HERE / "infer.py")],
                                input=json.dumps(EXAMPLE), text=True, capture_output=True, check=True)
        reply = json.loads(result.stdout)
        model = json.loads(MODEL.read_text(encoding="utf-8"))
        self.assertEqual(reply, predict(model, EXAMPLE))
        self.assertAlmostEqual(reply["probability"], 0.71132565045, places=9)
        self.assertEqual(reply["target"], "pass_or_distinction")

    def test_audit_records_only_schema_and_outcome(self):
        for payload, expected in [(json.dumps(EXAMPLE), "pass_or_distinction"), ("private-input", "none")]:
            result = subprocess.run([sys.executable, "-B", str(HERE / "infer.py"), "--audit"],
                                    input=payload, text=True, capture_output=True)
            event = json.loads(result.stderr.splitlines()[0])
            self.assertEqual(event["output"], expected)
            self.assertEqual(set(event), {"event", "schema_version", "input", "output"})
            self.assertNotIn(payload, result.stderr)
            self.assertNotIn("probability", result.stderr)
            self.assertEqual(result.returncode, 2 if expected == "none" else 0)

    def test_bad_shape_counts_and_recency_are_rejected(self):
        for wrong in ({}, EXAMPLE | {"active_days": True}, EXAMPLE | {"total_clicks": -1},
                      EXAMPLE | {"student": "extra"}, EXAMPLE | {"last_day_gap": 13}):
            with self.subTest(wrong=wrong), self.assertRaises(ValueError):
                vector(wrong)

    def test_malformed_cli_request_has_no_private_echo(self):
        result = subprocess.run([sys.executable, "-B", str(HERE / "infer.py")],
                                input="private-test-input", text=True, capture_output=True)
        self.assertEqual(result.returncode, 2)
        self.assertEqual(result.stdout, "")
        self.assertNotIn("private-test-input", result.stderr)


if __name__ == "__main__":
    unittest.main()
