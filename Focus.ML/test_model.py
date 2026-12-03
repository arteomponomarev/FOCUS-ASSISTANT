import json
from pathlib import Path
import subprocess
import sys
import unittest

import numpy as np

from infer import MODEL, predict, vector
from train import partition

HERE = Path(__file__).parent
EXAMPLE = json.loads((HERE / "example.json").read_text(encoding="utf-8"))


class ModelTests(unittest.TestCase):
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
