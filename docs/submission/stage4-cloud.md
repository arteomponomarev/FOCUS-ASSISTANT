# Stage 4 Cloud submission

**Status: public application and managed PostgreSQL verified.** [Open Focus Assistant](https://focus-assistant-5rnu.onrender.com). The repaired deployment `dep-dc8ukk59fdbs73ba9np0` became LIVE on December 4, 2026 at 00:17 Kyiv time (December 3 at 22:17 UTC), on [release `e9e7b3c22d8529dd72ae480610afc8ad4484fec1`](https://github.com/arteomponomarev/FOCUS-ASSISTANT/commit/e9e7b3c22d8529dd72ae480610afc8ad4484fec1).

| Claimed requirement | Implementation | How expert verifies |
|---|---|---|
| Git source and visible history | [Focus Assistant repository](https://github.com/arteomponomarev/FOCUS-ASSISTANT) | Open the source and main history without the owner's credentials |
| Public application and HTTPS | Live Git-connected Render Docker service with same-origin React and ASP.NET Core | Open the [application](https://focus-assistant-5rnu.onrender.com) and compare [the release endpoint](https://focus-assistant-5rnu.onrender.com/health/release) with the documented SHA |
| Managed service | Render-managed PostgreSQL 17 in Frankfurt with eight EF Core migrations applied | Check [public readiness](https://focus-assistant-5rnu.onrender.com/health/ready) and, with authorized access, the [database dashboard](https://dashboard.render.com/d/dpg-dc8tba67bikc73dneb7g-a) |
| Reproducible deployment | [Dockerfile](../../deployment/render.Dockerfile), [runbook](../deployment/render.md), [least-privilege role check](../../deployment/check-managed-runtime.sql) | Review the build, configure the secrets privately, and run migrations as the migration role |
| Secrets, networking and firewall | Render Secret File for the key ring, runtime environment secret, edge TLS, Caddy and Kestrel loopback, private PostgreSQL TLS, and verified TLS with a temporary IP allowlist for external migrations | Inspect redacted configuration and compare runtime role privileges with the migration role |
| CI/CD | Successful CI for the exact release and a manual Render API deployment. The GitHub CD workflow is configured with the service ID and hostname; its Render deploy key is pending | Inspect [Backend CI](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/47204822883), [Frontend CI](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/47204823038), [Vision CI](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/47204823075) and the [CD workflow](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/workflows/deploy-render.yml) |
| Smoke and persistence | Public HTTPS and [disposable-account smoke](../../scripts/smoke-managed.py) verified signup, login, telemetry ingestion, replay, analytics and PostgreSQL readback | Compare the production checks below and use the [runbook](../deployment/render.md#public-verification-and-persistence) to reproduce them |
| Availability December 11–23 | [Operations and cleanup plan](../deployment/render.md#december-1123-operations) | Check database expiration and quotas in the provider dashboard, allow for startup, monitor during the window and record incidents |

## Architecture

```mermaid
flowchart LR
    Visitor[Reviewer browser] -->|Public HTTPS| Edge[Render edge and TLS]
    Edge -->|Container PORT| Caddy[Caddy: React and same-origin API]
    Caddy -->|Loopback 8080| API[ASP.NET Core 10]
    API -->|Private network and required TLS| DB[Render-managed PostgreSQL 17]
    Git[Reviewed Git SHA] --> CI[GitHub Actions quality gates]
    CI --> Release[Reviewed commit deployed through Render API]
    Release --> Edge
```

## Resource inventory

| Type | Placement | Deployed evidence |
|---|---|---|
| Render workspace | My Workspace | `tea-dc8t759ksfps73agjt10` |
| Render Docker Web Service | `focus-assistant`, Free, Frankfurt | `srv-dc8ubk9ksfps73ca66n0`, [Render dashboard](https://dashboard.render.com/web/srv-dc8ubk9ksfps73ca66n0) |
| Render Postgres 17 | `focus-assistant-db`, Free, Frankfurt | `dpg-dc8tba67bikc73dneb7g-a`, Available, expires January 2, 2027 |
| Public TLS and hostname | Render managed | [focus-assistant-5rnu.onrender.com](https://focus-assistant-5rnu.onrender.com) verified from Windows |
| Runtime secrets | Render service environment and Secret Files | `ConnectionStrings__PostgreSQL` uses `focus_runtime` and private TLS. The existing key is mounted as `/etc/secrets/focus-key.xml` |
| Delivery | Manual Render API deploy and GitHub environment `production-render` | `dep-dc8ukk59fdbs73ba9np0` LIVE. GitHub has the service ID and hostname. A scoped Render deploy key is needed to run the GitHub workflow |

The [provider and cost comparison](../deployment/render.md#plan-selection) describes why Render Free is the preparation default and why it cannot guarantee immediate responses after idle time. Starter or any other paid resource requires separate approval. This guide makes no claim that Windows Agent, Unity, or a physical camera run on Render.

## Production verification on December 4, 2026

The original deploy `dep-dc8ubkhksfps73ca68e0` built successfully and exited before startup because both the runtime connection and Secret File were absent. The repair reused the existing service and database, uploaded the saved key, and configured `/health/ready`.

All eight EF migrations were applied against Render PostgreSQL through verified external TLS with hostname verification and a temporary `/32` rule. The latest migration is `20261123161834_AddCameraObservation`. The least-privilege check confirmed that `focus_runtime` has no schema DDL privileges. The temporary rule was removed and no external rules remained.

The public root and login route returned HTTP 200, and Chromium rendered the React sign-in page. The health and release endpoints returned HTTP 200 with the expected readiness and revision. Unauthenticated session requests and production Swagger returned HTTP 401. A synthetic account registered, signed in, completed a session with a goal and synthetic telemetry, replayed telemetry without duplicates, and retrieved the estimate and analytics. The disposable account was deleted.

Persistence was verified by creating a second disposable fixture, replacing the application instance through same-SHA deploy `dep-dc8umjafngtc73994gng`, and waiting until Render marked it LIVE. Public health and release checks passed again. The same account, session, goal, aggregates, estimate and analytics were read back from PostgreSQL, and the fixture account was deleted. The API restart operation did not expose a distinct deploy ID, so the recorded persistence evidence uses the traceable replacement deployment.

## Local release verification on December 3, 2026

The Linux image started with Caddy, ASP.NET Core, React and disposable PostgreSQL 17 in Docker. The test applied migrations separately, verified a same-origin SPA deep link and the release endpoint, and confirmed the protected API and disabled production Swagger UI. The smoke registered a synthetic account, submitted a session, goal and activity plus CV aggregates, replayed the batch to verify idempotency, and checked analytics. The session, telemetry, estimate and analytics remained readable after replacing the app container with the same key and database. The test then deleted the disposable account. These local checks used HTTP as the edge-to-container transport.

The revised role scripts were checked on a separate local PostgreSQL 17 server using both the default logical database name and an existing database with a different logical name. Both fixtures applied eight migrations through `20261123161834_AddCameraObservation`; the runtime role passed the privilege check and had no schema CREATE rights. A mismatched database target was rejected before bootstrap.
