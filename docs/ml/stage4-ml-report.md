# Stage 4 machine learning experiment

## What the experiment predicts

Given five aggregate Virtual Learning Environment (VLE) activity features from days 0–13, predict whether a learner later **passed or earned distinction** in that module presentation. The recorded outcomes are educational results. They provide no ground truth for attention, engagement, productivity or a Focus Assistant self-rating.

The experiment is motivated by Focus Assistant's use of coarse activity signals alongside a separately recorded outcome. Its features describe course interactions over two weeks. Keep the model offline because the live application's Windows and webcam signals have different semantics. Focus Engine remains a rule-based classifier. The local Vision worker uses a separately pretrained YuNet face detector. The OULAD models were fitted specifically for this experiment.

## Data and preprocessing

Source: Open University Learning Analytics Dataset by Jakub Kuzilek, Martin Hlosta and Zdenek Zdrahal, downloaded from the UCI distribution on December 3, 2026. License: CC BY 4.0. [UCI dataset and attribution](https://doi.org/10.24432/C5KK69) · [Data descriptor](https://doi.org/10.1038/sdata.2017.171).

- Source tables contain 32,593 enrollments and 10,655,280 interaction rows. The cohort has **27,890 enrollments**, **25,078 distinct learners**, and **1,042,676** retained positive-count interaction rows from days 0–13.
- One unit is a student × module × presentation enrollment. Include learners registered by day 0 who had not withdrawn before day 14. Exclude 45 missing registration dates. Where an unregistration date is missing, there is no recorded early withdrawal. Inspect the [metrics JSON](../../Focus.ML/metrics.json) for exact counts. 2,651 enrollments in the cohort had zero recorded early clicks.
- Recorded outcomes are Pass 12,258, Distinction 3,008, Fail 6,972 and Withdrawn 5,652. Positive class (Pass/Distinction) is 54.74% of the retained cohort. Negative class includes Fail and withdrawals at day 14 or later.
- Join tables on the three enrollment keys. Parse UCI's question marks in registration dates as missing. Validate labels, join cardinality, and the early observation fields. Aggregate interactions in chunks. No assessments, grades, demographic fields, course codes, personal identifiers or post-window clicks are model inputs. The learner ID is only a split key.

| Runtime feature | Meaning |
|---|---|
| `total_clicks` | Sum of provider click counts across days 0–13 |
| `active_days` | Number of days with a positive count |
| `distinct_sites` | Number of distinct VLE resources with a positive count |
| `last_day_gap` | 13 minus last active day, or 14 with zero clicks |
| `second_week_clicks` | Total clicks on days 7–13 |

Use the raw counts for the tree. For logistic regression, apply `log1p` and use mean/standard deviation learned only on training data. No categorical encoding or clipping is applied. Zero clicks are different from unknown activity for a deployment. The example uses fabricated **input counts** to exercise inference. Every training and held-out label comes from real OULAD outcomes.

## Models and evaluation

Split by learner using GroupShuffleSplit with seeds 20261203 and 20261204. Train/validation/test enrollment counts are **19,548 / 4,178 / 4,164**. The test set contains 3,762 learners and 2,330 positives. All repeated enrollments from one ID stay in one partition. Subjects may share courses across partitions because this experiment measures generalization to held-out learners; future courses or time periods require a separate evaluation.

Compare a most-frequent dummy, logistic regression (C=1, 500 iterations maximum), and a tree (maximum depth 5, minimum leaf 100). Select the learned model by validation macro F1 at threshold 0.5. Logistic was selected with validation macro F1 0.6196 versus 0.6163 for the tree. The test set was used after that choice.

| Model | Held-out accuracy | Macro F1 | ROC AUC | Positive precision | Positive recall | Positive F1 |
|---|---:|---:|---:|---:|---:|---:|
| Most-frequent | 0.5596 | 0.3588 | 0.5000 | 0.5596 | 1.0000 | 0.7176 |
| Logistic | 0.6184 | 0.5962 | 0.6479 | 0.6318 | 0.7622 | 0.6909 |
| Tree | 0.6165 | 0.5998 | 0.6385 | 0.6365 | 0.7335 | 0.6816 |

The selected logistic model improves macro F1 and accuracy over the dummy, with lower positive-class F1. The tree leads slightly on test macro F1. The validation-based selection is retained. Logistic confusion matrix (rows observed, columns predicted, class order negative/positive) is `[[799,1035],[554,1776]]`. Negative recall is 0.4357. These errors, observational data, possible accessibility and platform-use biases and the historic single-institution sample make the predictions unsuitable for evaluating individuals. No calibration or prospective external validation was performed.

## Reproduce training and inference

Use Python 3.12 and ordinary CPU. Training processes the compressed 44.6 MB source in chunks. The exported JSON inference program needs only Python standard library and five integers. It rejects malformed or contradictory inputs with a nonzero exit and no input echo.

```powershell
New-Item -ItemType Directory -Force artifacts/stage4 | Out-Null
Invoke-WebRequest -Uri 'https://archive.ics.uci.edu/static/public/349/open+university+learning+analytics+dataset.zip' -OutFile artifacts/stage4/oulad.zip
$expected = 'F2ED1902616C1FE8D2824D872C0B7D2D72BE435BF0124D077044FE4BE2C6D3E4'
if ((Get-FileHash artifacts/stage4/oulad.zip).Hash -ne $expected) { throw 'Unexpected OULAD archive' }
python -m venv artifacts/stage4/ml-venv
$python = '.\artifacts\stage4\ml-venv\Scripts\python.exe'
& $python -m pip install -r Focus.ML/requirements.txt
& $python -B Focus.ML/train.py artifacts/stage4/oulad.zip --output artifacts/stage4/reproduced
& $python -B -m unittest discover -s Focus.ML -v
Get-Content Focus.ML/example.json -Raw | & $python -B Focus.ML/infer.py --model artifacts/stage4/reproduced/model.json
```

The example returns `{"target":"pass_or_distinction","prediction":1,"probability":0.7113256504495455}`. Training checks numeric agreement with scikit-learn over all 4,164 test predictions. The versioned artifacts contain weights, scale parameters and aggregate metrics. Source data, identifiers and individual predictions belong outside Git.

## Requirement trace

| Requirement | Implementation | Verification |
|---|---|---|
| Genuine labeled dataset and license | UCI OULAD, completed outcomes | Verify DOI, SHA-256, source counts and class counts |
| Documented preprocessing and held-out evaluation | [Training and evaluation](../../Focus.ML/train.py) | Rerun grouped split and compare [metrics](../../Focus.ML/metrics.json) |
| Baseline and learned model | Dummy, logistic, depth-limited tree | Compare validation and held-out metrics separately |
| Working inference | [Model artifact](../../Focus.ML/model.json), [CLI](../../Focus.ML/infer.py) | Run example, error cases and held-out probability parity |
| Reproduction and tests | [Pinned dependencies](../../Focus.ML/requirements.txt), [tests](../../Focus.ML/test_model.py) | Run Python setup and test command above |
| Runtime integration | Optional offline CLI | Live Agent, Camera and Focus Engine need no ML runtime |

The author did not receive any further ML grading rubric for this checkpoint. The table covers the stated Stage 4 submission instructions.

## Repeated experiments and interpretation

Run `python -B Focus.ML/experiment.py --root artifacts/improvements-1798571511252/runs`
to compare local runs from the December verification. The [receipts](evidence/) record
the first two experiments and two repeats after adding the optional CLI audit. The
`--audit` flag emits one JSON event on stderr with the accepted input and output schema
or a rejection. It omits vectors, identifiers, probabilities and predicted classes.
The default CLI remains unchanged. The privacy tests include malformed inputs.

The [coverage record](evidence/coverage.txt) combines seven tests and real experiments.
Coverage 7.10.7 measured 243 of 285 statements (85%) in train, inference, experiment
and benchmark. The test harness and standalone plotting utility are outside this scope.
CLI subprocesses are not traced. This is combined execution coverage. For reproduction
use `python -B -m coverage run --source=Focus.ML -m unittest discover -s Focus.ML -v`,
then `coverage run --append --source=Focus.ML` with experiment.py and benchmark.py
and `coverage report --omit="*/test_model.py,*/plot_evidence.py"`. Measure latency
separately without instrumentation. The [final raw series](evidence/latency.json) and
[chart](evidence/latency.png) use an uninstrumented process.


The local [experiment runner](../../Focus.ML/experiment.py) records a unique run under `oulad-early-vle-v1`. Its receipt is written last. History validates the hashes of the archived source, model, metrics and importance before displaying comparable results. The Git base is recorded separately from working-tree hashes. Four runs on 29 December 2026 reproduced the original model and metrics byte for byte. The validation macro F1 was 0.619617 and test macro F1 was 0.596164. The 4,164 held-out probabilities agreed with scikit-learn. The original task, label, five features, split and limitations remain as described above.

[Run 1](evidence/5867e10e15e2427cb7bab5488b50f5d9.json) · [Run 2](evidence/75885d82835e487fb1d748592a3861bc.json) · [Model](../../Focus.ML/model.json)

```powershell
python -B Focus.ML/experiment.py artifacts/stage4/oulad.zip
python -B Focus.ML/experiment.py
python -B Focus.ML/benchmark.py --output artifacts/ml-runs/latency.json
python -m pip install -r Focus.ML/requirements-plots.txt
```

For reproduction, verify the archive digest above and install the pinned training requirements. In a saved run directory execute `python -B experiment.py <archive> --root <new-root>`. Copy one run's importance.json alongside latency.json and run `python -B Focus.ML/plot_evidence.py artifacts/ml-runs`. Run directories contain the original code and artifacts. Published receipts reference the versioned model and metrics. The history is local and provides no remote dashboard or shared service.

### Inference latency

[Script](../../Focus.ML/benchmark.py) · [Raw timings and versions](evidence/latency.json) · [Chart](evidence/latency.png)

Windows 11 build 26300, AMD Ryzen 7 5800H, 8 cores and 16 logical processors, Python 3.12.9. Input example.json, one record, identical model. Each warm path used 30 warm-ups and 1,000 paired measurements with alternating order. Units are microseconds. The first JSON load took 137.0 µs and the first prediction took 23.1 µs. The separate CLI test includes a new process and JSON I/O, 20 runs without warm-up. No disk cache flushing was performed.

| Path | Median µs | p95 µs | SD µs |
|---|---:|---:|---:|
| Load JSON only | 111.00 | 126.41 | 8.34 |
| Load and predict per request | 125.60 | 151.63 | 12.82 |
| Reuse loaded model | 5.40 | 6.61 | 1.27 |
| Fresh CLI | 58581.90 | 61587.28 | 1316.81 |

Reuse reduced the warm median by a factor of 23.3 for this input. Both paths use the same validated feature vector and predictor. Every paired prediction matched. The one-shot CLI continues to load the model once per invocation. The measured improvement applies to repeated calls in one process. It cannot be extrapolated to a network service or other hardware.

### Permutation importance

[Measurements](evidence/importance.json) · [Chart](evidence/importance.png)

The selected fitted pipeline was evaluated on 4,178 validation records. The test set was excluded. Each feature was shuffled 30 times with seed 20261203. The table shows the decrease in macro F1 from the validation baseline. Values are mean and standard deviation across permutations.

| Feature | Mean decrease | SD |
|---|---:|---:|
| total_clicks | 0.06999 | 0.00765 |
| active_days | 0.02599 | 0.00432 |
| second_week_clicks | 0.01453 | 0.00376 |
| distinct_sites | 0.00602 | 0.00247 |
| last_day_gap | -0.00075 | 0.00087 |

Total clicks had the largest measured contribution here. The small negative estimate for last_day_gap is close to zero. Correlated counts can substitute for each other. Shuffling can produce implausible combinations and the variation across permutations is not a population confidence interval. These observations concern course outcomes in OULAD. They give no causal or real-time concentration interpretation.
