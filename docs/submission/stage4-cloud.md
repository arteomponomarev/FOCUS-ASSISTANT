# Stage 4 Cloud submission

**Status: BLOCKED pending provider access and public verification.** The Render profile and CI/CD workflow can be reviewed in Git. No public URL, cloud instance ID, deployment timestamp, fulfilled availability window or production smoke result is claimed here.

| Claimed requirement | Implementation | How expert verifies |
|---|---|---|
| Git source and visible history | [Focus Assistant repository](https://github.com/arteomponomarev/FOCUS-ASSISTANT) | Open the source and main history without the owner's credentials |
| Public application and HTTPS | Proposed Git-connected Render Docker service, with the same-origin React SPA and API | After provisioning, open the real `.onrender.com` site and compare `/health/release` with the release SHA. Public verification is pending |
| Managed service | Proposed Render-managed PostgreSQL 17 in the service region | Review the redacted provider inventory, verify `/health/ready` and database identity. No instance is provisioned in the evidence supplied |
| Reproducible deployment | [Dockerfile](../../deployment/render.Dockerfile), [runbook](../deployment/render.md), [least-privilege role check](../../deployment/check-managed-runtime.sql) | Review the build, configure the secrets privately, and run migrations as the migration role |
| Secrets, networking and firewall | Render Secret Files for the key ring, runtime environment secret, provider edge TLS, Caddy and Kestrel loopback, PostgreSQL VerifyFull plus IP allowlist | Inspect redacted configuration, check the deployed service and compare runtime role privileges with the migration role |
| CI/CD | [Exact-SHA deploy workflow](../../.github/workflows/deploy-render.yml) with protected environment, revision check and public smoke | Inspect [Actions](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions) for the actual deploy run and artifact. A provider deploy was not run |
| Smoke and persistence | [Disposable-account smoke](../../scripts/smoke-managed.py) and [restart verification](../deployment/render.md#public-verification-and-persistence) | Run on the real public host after deployment, restart the same revision, recheck data, delete only the synthetic account |
| Availability December 11–23 | [Operations and cleanup plan](../deployment/render.md#december-1123-operations) | Check database expiration and quotas in the provider dashboard, allow for startup, monitor during the window and record incidents |

## Architecture

```mermaid
flowchart LR
    Visitor[Reviewer browser] -->|Public HTTPS| Edge[Render edge and TLS]
    Edge -->|Container PORT| Caddy[Caddy: React and same-origin API]
    Caddy -->|Loopback 8080| API[ASP.NET Core 10]
    API -->|VerifyFull plus allowlist| DB[Render-managed PostgreSQL 17]
    Git[Reviewed Git SHA] --> CI[GitHub Actions quality gates]
    CI -->|Approved deploy commit| Edge
```

## Resource inventory

| Type | Planned placement | Deployed evidence |
|---|---|---|
| Render Docker Web Service | Free plan, Frankfurt if available, one instance | Pending owner provisioning, actual name, region and URL |
| Render Postgres 17 | Free managed instance in the same region | Pending owner provisioning, database ID and expiry |
| Public TLS and hostname | Render managed | Pending service URL and an external HTTPS test |
| Runtime secrets | Render private environment and secret file | Pending owner configuration |
| Delivery | GitHub environment `production-render`, gated manual workflow | Pending provider key, service ID and first successful deploy run |

The [provider and cost comparison](../deployment/render.md#plan-selection) describes why Render Free is the preparation default and why it cannot guarantee immediate responses after idle time. Starter or any other paid resource requires separate approval. This guide makes no claim that Windows Agent, Unity, or a physical camera run on Render.

## Local release verification on December 3, 2026

The Linux image started with Caddy, ASP.NET Core, React and disposable PostgreSQL 17 in Docker. The test applied migrations separately, verified a same-origin SPA deep link and the release endpoint, and confirmed the protected API and disabled production Swagger UI. The smoke registered a synthetic account, submitted a session, goal and activity plus CV aggregates, replayed the batch to verify idempotency, and checked analytics. The session, telemetry, estimate and analytics remained readable after replacing the app container with the same key and database. The test then deleted the disposable account. These checks used local HTTP as the edge-to-container transport. Provider HTTPS, the database firewall, managed PostgreSQL privileges and public availability require verification in the actual deployment.
