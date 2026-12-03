# Stage 4 Cloud submission

**Status: BLOCKED pending authenticated deployment and public verification.** The owner identified an existing managed database. Its live status, applied schema, web service, deploy ID, public endpoint and production smoke remain to be verified.

| Claimed requirement | Implementation | How expert verifies |
|---|---|---|
| Git source and visible history | [Focus Assistant repository](https://github.com/arteomponomarev/FOCUS-ASSISTANT) | Open the source and main history without the owner's credentials |
| Public application and HTTPS | Proposed Git-connected Render Docker service, with the same-origin React SPA and API | After provisioning, open the real `.onrender.com` site and compare `/health/release` with the release SHA. Public verification is pending |
| Managed service | Existing owner-reported Render-managed PostgreSQL 17 in Frankfurt | Review the [database dashboard](https://dashboard.render.com/d/dpg-dc8tba67bikc73dneb7g-a) with authorized access. Verify identity, migration count and `/health/ready` after deployment |
| Reproducible deployment | [Dockerfile](../../deployment/render.Dockerfile), [runbook](../deployment/render.md), [least-privilege role check](../../deployment/check-managed-runtime.sql) | Review the build, configure the secrets privately, and run migrations as the migration role |
| Secrets, networking and firewall | Render Secret File for the key ring, runtime environment secret, edge TLS, Caddy and Kestrel loopback, private PostgreSQL TLS, and verified TLS with a temporary IP allowlist for external migrations | Inspect redacted configuration and compare runtime role privileges with the migration role |
| CI/CD | [Exact-SHA deploy workflow](../../.github/workflows/deploy-render.yml) with protected environment, revision check and public smoke | Inspect [Actions](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions) for the actual deploy run and artifact. A provider deploy was not run |
| Smoke and persistence | [Disposable-account smoke](../../scripts/smoke-managed.py) and [restart verification](../deployment/render.md#public-verification-and-persistence) | Run on the real public host after deployment, restart the same revision, recheck data, delete only the synthetic account |
| Availability December 11–23 | [Operations and cleanup plan](../deployment/render.md#december-1123-operations) | Check database expiration and quotas in the provider dashboard, allow for startup, monitor during the window and record incidents |

## Architecture

```mermaid
flowchart LR
    Visitor[Reviewer browser] -->|Public HTTPS| Edge[Render edge and TLS]
    Edge -->|Container PORT| Caddy[Caddy: React and same-origin API]
    Caddy -->|Loopback 8080| API[ASP.NET Core 10]
    API -->|Private network and required TLS| DB[Render-managed PostgreSQL 17]
    Git[Reviewed Git SHA] --> CI[GitHub Actions quality gates]
    CI -->|Approved deploy commit| Edge
```

## Resource inventory

| Type | Planned placement | Deployed evidence |
|---|---|---|
| Render workspace | My Workspace | Owner-reported ID `tea-dc8t759ksfps73agjt10` |
| Render Docker Web Service | `focus-assistant`, Free, Frankfurt | Service ID, URL and deploy pending authenticated provisioning |
| Render Postgres 17 | `focus-assistant-db`, Free, Frankfurt | Owner-reported ID `dpg-dc8tba67bikc73dneb7g-a`, Available, expires January 2, 2027 |
| Public TLS and hostname | Render managed | Pending service URL and an external HTTPS test |
| Runtime secrets | Render private environment and secret file | Pending owner configuration |
| Delivery | GitHub environment `production-render`, gated manual workflow | Pending provider key, service ID and first successful deploy run |

The [provider and cost comparison](../deployment/render.md#plan-selection) describes why Render Free is the preparation default and why it cannot guarantee immediate responses after idle time. Starter or any other paid resource requires separate approval. This guide makes no claim that Windows Agent, Unity, or a physical camera run on Render.

## Local release verification on December 3, 2026

The Linux image started with Caddy, ASP.NET Core, React and disposable PostgreSQL 17 in Docker. The test applied migrations separately, verified a same-origin SPA deep link and the release endpoint, and confirmed the protected API and disabled production Swagger UI. The smoke registered a synthetic account, submitted a session, goal and activity plus CV aggregates, replayed the batch to verify idempotency, and checked analytics. The session, telemetry, estimate and analytics remained readable after replacing the app container with the same key and database. The test then deleted the disposable account. These checks used local HTTP as the edge-to-container transport. Provider HTTPS, the database firewall, managed PostgreSQL privileges and public availability require verification in the actual deployment.

The revised role scripts were checked on a separate local PostgreSQL 17 server using both the default logical database name and an existing database with a different logical name. Both fixtures applied eight migrations through `20261123161834_AddCameraObservation`; the runtime role passed the privilege check and had no schema CREATE rights. A mismatched database target was rejected before bootstrap. This result is local. The Render migration count and private TLS connection remain outstanding.
