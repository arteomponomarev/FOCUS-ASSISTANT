# Stage 4 CI/CD evidence

The following Stage 4 deployment record is historical. See the [December review](../defense/final-diploma-audit.ru.md) and [local verification](../defense/final-criteria-improvements.ru.md) for subsequent revisions.

The [public Focus Assistant application](https://focus-assistant-5rnu.onrender.com) is LIVE on Render Free in Frankfurt. The reviewed release is `e9e7b3c22d8529dd72ae480610afc8ad4484fec1`. Its current LIVE deploy, `dep-dc8umjafngtc73994gng`, was triggered through the Render API. GitHub Actions has verified the source and build. The separate GitHub production workflow still needs a scoped Render key before it can deploy.

| Area | Evidence | Reviewer verification |
|---|---|---|
| CI structure | [Backend CI](../../.github/workflows/backend-ci.yml), [Frontend CI](../../.github/workflows/frontend-ci.yml), [Vision CI](../../.github/workflows/vision-ci.yml), [ML inference CI](../../.github/workflows/ml-ci.yml) | Pushes to `main` trigger all four, including documentation-only pushes |
| Build and unit tests | [Backend run 47204822883](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/47204822883) | Inspect Release build, locked dependencies, xUnit, and the 80% business-logic coverage gate |
| Integration tests | [Backend run 47204822883](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/47204822883) | Inspect PostgreSQL integration, OpenAPI validation, and Compose smoke |
| Frontend tests | [Frontend run 47204823038](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/47204823038) | Inspect typecheck, lint, formatting, npm audit, Vitest, build, and Playwright against PostgreSQL |
| Vision and ML tests | [Vision run 47204823075](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/47204823075), [ML run 47204822699](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/47204822699) | Both passed on the reviewed release. Vision is a deploy gate. The offline ML experiment reports independently |
| Secret scanning | [Backend run secret-scan job](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/47204822883) | Gitleaks ran against Git history. The job is included in the required Backend conclusion |
| Container and artifacts | [Dockerfile](../../deployment/render.Dockerfile), [Render container smoke](../../deployment/test-render.sh), [CI test artifact](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/47204822883) | Check the tested container and `backend-test-evidence`. Render builds the reviewed source directly |
| Release identity | [Exact-SHA gate](../../deployment/check-release-ci.sh) and [public revision](https://focus-assistant-5rnu.onrender.com/health/release) | Compare the requested commit, Render commit, and public response |
| Production deployment | [Render service](https://dashboard.render.com/web/srv-dc8ubk9ksfps73ca66n0), [Cloud evidence](stage4-cloud.md) | Verify the existing Free service. The observed rollout used Render API. The GitHub CD execution remains outstanding |
| Environment and secrets | [Deploy workflow](../../.github/workflows/deploy-render.yml) and GitHub environment `production-render` | Check the `main`-only deployment branch rule, matching service ID and hostname variables, and add the environment secret `RENDER_API_KEY` |
| Post-deploy smoke | [Disposable-account smoke](../../scripts/smoke-managed.py), [Cloud test evidence](stage4-cloud.md) | Verify public TLS, readiness, SPA, authentication and persisted session data. The manual HTTPS run passed; workflow execution remains outstanding |
| Failure handling | [Deploy workflow](../../.github/workflows/deploy-render.yml) and the failure cases below | Check preflight and poll exits. The workflow retains an accepted deployment ID in its artifact even when a later step fails |
| Rollback | [Recovery procedure](#rollback) | Verify the previous green SHA and schema compatibility before dispatch. The current live build was kept during the audit |

## Release controls

```mermaid
flowchart TD
    PR[PR or main push] --> CI[Backend Web Vision ML Desktop CI]
    CI --> Artifacts[Reports and tested outputs]
    Main[Manual dispatch on main] --> Check[Verify requested SHA and CI]
    Check --> Dry[Default preflight report]
    Check --> Approval[Explicit deployment and schema review]
    Approval --> Render[Protected production-render environment]
    Render --> Readiness[Render revision and public health checks]
    Readiness --> Smoke[Disposable API smoke and evidence]
    Local[Reviewed clean Windows source] --> Windows[Manual Windows packaging and verification]
    Windows --> Draft[Approved release draft]
    Smoke --> Publish[Separate release authorization]
    Draft --> Publish
```

Local development uses the working tree, a disposable PostgreSQL instance and a separate
Windows output folder. Browser tests start isolated servers. CI uses locked dependencies
and publishes test results. Production uses a reviewed revision, external PostgreSQL and
a mounted secret file. The December audit recorded a Render API deployment on 7957e0f
and Windows 0.4.0. The local 0.4.1 candidate requires newer API contracts and migrations.
[Artifact inventory and compatibility](../desktop/distribution.md).


- The operator dispatches `Deploy reviewed Render release` from `main`, enters a full lowercase SHA and sets `deploy=true`. The default `false` executes preflight only. Production also requires `schema_ready=true` after the compatibility review.
- The requested commit must be in the history of the dispatched `main` and contain the Render Dockerfile. The latest push run for each of Backend, Frontend and Vision CI must have succeeded on that exact SHA. Missing, pending or failed runs stop the release.
- The documentation-only commit `cc0fc3b67d8284e0272415e859fca1dfa2b2d50d` had successful [Backend](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/47216922500), [Frontend](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/47216922301), [Vision](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/47216922300), and [ML](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/47216922241) jobs. The chosen deployment target remains the application revision already verified in production.
- The GitHub token has `contents: read` and `actions: read`. Checkout credentials are not persisted. The two production actions are pinned to commit SHAs. The Render key travels through the HTTP header on standard input and is confined to the Render deployment step.
- `production-render` allows only `main`. GitHub reported no required reviewers in that environment and no protection on `main` during the audit. Review is an operator step before dispatch. The concurrency group serializes GitHub production runs. Render Auto-Deploy is off.
- The workflow triggers deployments only on the configured service. Its Render API requests do not create or resize cloud resources. The current release uses the already applied eight migrations, and the container starts under the runtime role without a migration step.

## Configure and execute production CD

In the existing Render workspace, create a scoped API key with **Deploys → Run**. In the GitHub repository, open **Settings → Environments → production-render → Add environment secret** and store it as `RENDER_API_KEY`. The two environment variables `RENDER_SERVICE_ID` and `RENDER_PUBLIC_HOST` already match the LIVE service. Repository-level credentials are unnecessary for this configuration. [Render scoped key permissions](https://render.com/docs/api-keys#deploys) · [GitHub environments](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments)

Run the [GitHub production workflow](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/workflows/deploy-render.yml) with branch `main`, a currently reviewed compatible SHA, `schema_ready=true` and `deploy=true`. Require a successful job, a LIVE Render deployment with the same SHA, and a passing public smoke in the `render-deployment-evidence` artifact. The artifact records the Render deployment ID after acceptance, even if a later check fails.

| Failure | Expected behavior |
|---|---|
| Invalid source SHA, source outside main, or missing/failed CI | Stop before any Render API call |
| Missing key, invalid service ID or invalid public hostname | Stop before sending the deploy request |
| Render rejects the key or service | Fail the step with the HTTP error and a sanitized diagnostic |
| Build or startup failure, or rollout timeout | Fail the job with the deploy ID if Render accepted the request |
| Wrong provider SHA, wrong public SHA, failed TLS, readiness, protection or smoke | Fail the job, retaining available deployment evidence |

Local verification ran actionlint, Bash syntax checks, and 19 cases through the workflow shell steps with local Render and GitHub test fixtures. It exercised the exact-SHA CI gate, missing credentials, destination validation, rejected requests, build and startup failures, both revision checks, HTTP authorization, and smoke failure propagation. The test also checked that the credential was absent from curl arguments and that an accepted deploy ID survived later failures.

Gitleaks found no leaks in the repository history or in the sampled verify-job logs from Backend run 47204822883 and Frontend run 47204823038. Production CD has no run logs yet.

The external audit independently passed the public HTTPS and revision checks, then ran `python -B scripts/smoke-managed.py single https://focus-assistant-5rnu.onrender.com --vision`. It registered a disposable account, signed in, created and completed a session with a goal, replayed synthetic telemetry, read the session and analytics, and deleted the test account. The separate [same-SHA container replacement test](stage4-cloud.md#production-verification-on-december-4-2026) covers data persistence across deployments.

## Rollback

1. Select the previously healthy SHA from the live release evidence. Check that the already-applied PostgreSQL schema is compatible with its application.
2. Use the same gated workflow to explicitly deploy the earlier SHA. This rebuilds it with current Render settings. A native Render Dashboard rollback is also available for retained builds. Review the settings Render will reuse before choosing it.
3. Wait for LIVE, compare `/health/release`, run the public smoke and keep Auto-Deploy off. Application rollback leaves the database migrations in place. If schema changes are incompatible, plan a separate database recovery and verified backup before action.

[Render rollback behavior](https://render.com/docs/rollbacks) · [Focus Assistant runbook](../deployment/render.md)
