# Stage 4 Machine Learning submission

Focus Assistant includes a separate supervised experiment on genuine Open University module outcomes. The model predicts Pass/Distinction from days 0–13 of VLE interaction aggregates. Its scope is the documented OULAD cohort.

| Claimed requirement | Implementation | How expert verifies |
|---|---|---|
| Git history and report | [Repository](https://github.com/arteomponomarev/FOCUS-ASSISTANT) and [ML report](../ml/stage4-ml-report.md) | Open report and review the classification target and scope |
| Dataset and license | [UCI OULAD](https://doi.org/10.24432/C5KK69) and the [pinned archive verification](../ml/stage4-ml-report.md#reproduce-training-and-inference) | Download and compare the checksum |
| Preprocessing, training, validation and evaluation | [Reproducible script](../../Focus.ML/train.py) | Run with pinned dependencies, verify same participant-disjoint partition sizes and metrics |
| Measured held-out results | [Persistent benchmark results](../../Focus.ML/metrics.json) | Compare dummy, logistic and decision tree on 4,164 held-out enrollments. Validate selection on validation macro F1 |
| Model and use | [Safe JSON weights](../../Focus.ML/model.json), [CLI](../../Focus.ML/infer.py) and [example](../../Focus.ML/example.json) | Pipe the example into the CLI and check the returned class and probability |
| Local experiment tracking | [Runner](../../Focus.ML/experiment.py) and [four receipts](../ml/stage4-ml-report.md#repeated-experiments-and-interpretation) | Verify source and artifact hashes, compare runs |
| Privacy controls | [CLI](../../Focus.ML/infer.py) with `--audit` | Inspect only schema and acceptance in stderr, including rejected inputs |
| Coverage | [Coverage report](../ml/evidence/coverage.txt) | Distinguish the combined experiment and test run from unit coverage |
| Inference latency | [Benchmark](../../Focus.ML/benchmark.py) and [measurements](../ml/evidence/latency.json) | Compare paired warm paths separately from CLI startup |
| Permutation importance | [Validation results](../ml/evidence/importance.json) and [chart](../ml/evidence/importance.png) | Check seed, 30 permutations, validation-only input and limitations |
| Automated tests | [Model tests](../../Focus.ML/test_model.py), [CI](../../.github/workflows/ml-ci.yml) | Run unittest and review the GitHub Actions run for the checked commit |

The [report](../ml/stage4-ml-report.md) includes uncertainty, error rates, bias and deployment limits. The experiment is reproducible independently of PostgreSQL, the Windows Agent and the webcam.
