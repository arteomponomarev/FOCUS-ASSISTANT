# Render deployment runbook

The deployment uses a single Git-connected Render Docker Web Service and the existing, same-region Render-managed PostgreSQL instance. Render owns public TLS on the service's `.onrender.com` hostname. Caddy serves the React build, and the same origin sends API requests to Kestrel on port 8080 on the container loopback. Keep the Render service's public HTTP port at its assigned `PORT` (10000 by default). This container assumes Render's HTTPS enforcement at the network edge. The API trusts only its loopback proxy. Caddy replaces forwarded scheme and IP values before calling Kestrel. The authentication limiter therefore sees the Render edge addresses, which may be shared by multiple visitors. Windows capture, Unity and physical webcam processing remain local.

The deployment uses workspace `tea-dc8t759ksfps73agjt10`, [the existing Free Docker web service](https://dashboard.render.com/web/srv-dc8ubk9ksfps73ca66n0), and [focus-assistant-db](https://dashboard.render.com/d/dpg-dc8tba67bikc73dneb7g-a), a Free PostgreSQL 17 instance in Frankfurt. The database expires on January 2, 2027 according to Render. The PostgreSQL database name is `focus_assistant_db`. The app is available at [the public Focus Assistant URL](https://focus-assistant-5rnu.onrender.com). See the [production evidence and deployed revision](../submission/stage4-cloud.md).

## Recovery from the first deployment failure

The original deploy `dep-dc8ubkhksfps73ca68e0` built successfully and exited with status 2 in `deployment/start-render.sh`. Render had no service environment variables or Secret Files at inspection. The entrypoint requires `ConnectionStrings__PostgreSQL` and the nonempty file `/etc/secrets/focus-key.xml` before it starts Caddy or ASP.NET Core. Store `focus-key.xml` under **Secret Files** using that exact filename. Use the existing key for redeployments. Save the runtime connection separately, configure the HTTP health check as `/health/ready`, then deploy the reviewed commit. Production mode and the key directory `/var/focus/keys` come from the Docker image. [Render Secret Files](https://render.com/docs/configure-environment-variables#secret-files)

## Plan selection

| Option | Planning cost | Decision |
|---|---:|---|
| Render Free Web Service + Free Postgres | $0 for the two free instances within included quotas | Selected path if the owner can provision a free account. Idle spin-down after 15 min and typical wake of about one minute. Free Postgres expires 30 days after creation, allows 1 GB and has no backups. This tier cannot guarantee availability without cold starts. |
| Render Starter + Free Postgres | $7/month list price plus possible usage charges | Same deployment after owner approval. Paid compute avoids idle spin-down. The free database still expires and can have maintenance interruptions. |
| Heroku Basic + Essential-0 | $7 + $5/month list prices | Basic has 512 MB RAM. Consider only after verifying active Student Pack credit and account eligibility. GitHub lists $13/month credit for 24 months. Excess charges are possible and no credit has been confirmed here. |
| DigitalOcean Droplet + Managed PostgreSQL | Basic 1 GiB Droplet around $6/month plus managed database from $15/month | [Existing separate delivery path](managed-cloud.md). Requires spending approval, a public host setup and managed database access. |

[Render free constraints](https://render.com/docs/free) · [Render Docker pricing](https://render.com/hosting/docker) · [Heroku pricing](https://www.heroku.com/pricing/) · [Student credit](https://education.github.com/pack) · [DigitalOcean Droplets](https://www.digitalocean.com/pricing/droplets) · [Managed databases](https://www.digitalocean.com/pricing/managed-databases)

## Owner provisioning walkthrough

Wait for the reviewed `main` SHA to pass Backend, Frontend and Vision CI before deploying. For this application, use the existing Free service. Keep automatic deployments off for subsequent releases.

1. Sign in to Render and authorize the GitHub connection for this repository. Confirm your dashboard's actual Free quotas and expected charges. Stop before accepting any paid resource without approval. Use an isolated academic demo account and only synthetic sessions.
2. Verify the existing database ID, region, database name, status and expiration. Remove any unrestricted external access rule. For migration from Windows, temporarily allow only your administration IP (`/32` for IPv4) and use the database's full **external** hostname. Use `SSL Mode=VerifyFull` in Npgsql and `sslmode=verify-full` in libpq. If libpq cannot load system roots, export a PEM bundle from the trusted Windows CA store and set `PGSSLROOTCERT` for libpq and `Root Certificate` for Npgsql to that bundle. The verified migration used this explicit bundle. [Render networking and certificates](https://render.com/docs/postgresql-creating-connecting)
3. Use psql as the provider database owner and verify you connected to the expected database. On an empty schema, create independent logins `focus_migrate` and `focus_runtime` with no admin attributes or membership. Use interactive psql `\password focus_migrate` and `\password focus_runtime` to set generated passwords. Set `expected_database` in psql to the actual database name from Render's Info page before executing any of the three role scripts. Run [bootstrap-managed.sql](../../deployment/bootstrap-managed.sql) as the owner. The bootstrap rejects a mismatched database or an existing public schema with tables. If the schema has already been initialized, inspect its owners, grants and migration history before proceeding. Use hidden prompts or a private credential store for passwords.
4. Build the **reviewed commit** in Release locally. In the migration process environment only, set `ConnectionStrings__PostgreSQL` using migrator credentials. Use the same external host and `SSL Mode=VerifyFull;Maximum Pool Size=2`. Execute the reviewed schema and then the grant script through the migrator SQL session. Run [check-managed-runtime.sql](../../deployment/check-managed-runtime.sql) through the runtime role before creating or releasing the web service. Apply new migrations in a separate reviewed change. Free web instances do not support pre-deploy commands or one-off jobs.

   ```powershell
   dotnet restore 'FOCUS ASSISTANT.slnx' --locked-mode
   dotnet build Focus.Api -c Release --no-restore -warnaserror
   # Set the migrator connection securely in this process before running this.
   dotnet .\Focus.Api\bin\Release\net10.0\Focus.Api.dll --migrate
   Remove-Item Env:ConnectionStrings__PostgreSQL
   ```

   In each psql session, run `\set expected_database '<database name from Render Info>'` with the actual name. In the owner session run `\i deployment/bootstrap-managed.sql`. After EF migrations, run `\i deployment/grant-managed-runtime.sql` as the migration role and `\i deployment/check-managed-runtime.sql` as the runtime role. The runtime can separately run `SELECT count(*) FROM public."__EFMigrationsHistory";` to record the applied migration count. Remove the temporary external IP after validation. See [existing role and verification instructions](managed-cloud.md).

5. Reuse the saved Data Protection key on the existing service. For a first installation with no saved key, generate one in a private directory on the operator's Windows machine. The Development API initializes the ring on startup when pointed at that directory. The placeholder connection below satisfies startup configuration validation. Stop the process with Ctrl+C after startup. Upload the **key XML content** to a Render Secret File named `focus-key.xml`.

   ```powershell
   $dir = Join-Path (Get-Location) ('artifacts/stage4/render-keys-' + [Guid]::NewGuid().ToString('N'))
   $env:Authentication__KeyDirectory = $dir
   $env:ConnectionStrings__PostgreSQL = 'Host=127.0.0.1;Database=focus_key_setup;Username=focus_key_setup'
   $env:DOTNET_ENVIRONMENT = 'Development'
   dotnet .\Focus.Api\bin\Release\net10.0\Focus.Api.dll --urls http://127.0.0.1:18113
   Remove-Item Env:ConnectionStrings__PostgreSQL,Env:Authentication__KeyDirectory
   Get-ChildItem -LiteralPath $dir -Filter 'key-*.xml'
   ```

   Keep the same secret across evaluation redeploys. The non-root app copies it into an owner-only writable folder on each boot. Platform secret storage and process permissions protect this seed. Default ASP.NET key lifetime is 90 days. Create it for this evaluation so it stays valid through December 23. Longer-term operation needs durable rotation and encrypted backups of the ring. Do not copy a Developer or real production key from another environment.

6. On the existing Git-connected **Free Docker Web Service** `focus-assistant` in Frankfurt, verify branch `main`, blank Root Directory, Docker Build Context `.`, and Dockerfile Path `./deployment/render.Dockerfile`. Leave Docker Command blank to use the image entrypoint. Turn **Auto-Deploy Off**, add the secret file and set the health check path to `/health/ready` before triggering the reviewed commit.
7. Set the Render Web Service secret environment variable `ConnectionStrings__PostgreSQL` with the runtime role only. Use the actual private hostname and port from the database's internal connection details, the logical database name, the `focus_runtime` login, `SSL Mode=Require` and `Maximum Pool Size=8`. On Render's private network `Require` prevents plaintext fallback; Render uses a self-signed certificate there. For any external connection, use the full external hostname with `SSL Mode=VerifyFull` and a narrowly scoped IP allowlist. Leave CORS origins unset for the same-origin frontend. The image sets both .NET environment settings to Production. Set GitHub environment `production-render` with protection where available, a Render API key in `RENDER_API_KEY`, and variables `RENDER_SERVICE_ID` and `RENDER_PUBLIC_HOST` (hostname only). Restrict the key to the required workspace and permissions and revoke it after evaluation. [Render private network](https://render.com/docs/private-network) · [PostgreSQL SSL modes](https://render.com/docs/postgresql-creating-connecting#connect-to-your-database)
8. After exact-SHA Backend, Frontend and Vision CI pass, dispatch [Deploy reviewed Render release](../../.github/workflows/deploy-render.yml) from `main` with the full SHA, `schema_ready=true` and `deploy=true`. The workflow requests that SHA, waits for Render to mark it live, verifies the reported commit and compares it with public `/health/release`. It checks React and exercises the API over verified public HTTPS using a synthetic account. Logs and an evidence artifact record the result. For rollback, dispatch with a previously healthy, green SHA containing the Render profile. Check EF schema compatibility first and do not downgrade a database manually. A failed readiness gate means diagnose DB permissions, certificates, deployment logs or migration state before retrying.

## Public verification and persistence

Record the actual URL, service and database IDs, region, deployed SHA, deploy ID, UTC timestamp, Actions run and public health results. From outside Render, open the React app and check HTTPS, JSON login, protected requests and error redaction. Select a cold browser tab to understand the free-tier startup delay. The [December 4 verification](../submission/stage4-cloud.md#production-verification-on-december-4-2026) records a confirmed replacement deployment of the same SHA. To reproduce it, use a throwaway account and wait for a separately identifiable LIVE deployment of the reviewed SHA before re-reading the fixture:

```powershell
python -B scripts/smoke-managed.py prepare $origin --state artifacts/stage4/render-smoke.json --vision
# Deploy the same revision in Render. Wait for the new deployment to be LIVE and /health/release to match.
python -B scripts/smoke-managed.py verify $origin --state artifacts/stage4/render-smoke.json --cleanup
```

Use the same generated synthetic password at both hidden prompts. Those commands verify auth, sessions, goals, synthetic telemetry, analytics, persistence and deletion. The state file contains synthetic identifiers and stays outside Git.

## December 11–23 operations

Verify that the existing instance's dashboard still shows an expiration later than December 23. Review workspace Free hours, storage, bandwidth and build-minute budget. Open the public application and probe `/health/ready` before evaluation, and make reasonable operational spot checks during the window. Allow a cold start and retry once. Follow the provider's policy for any monitoring, and avoid synthetic keep-alive traffic. Enable only approved notification destinations. If availability becomes a problem, inspect Render events and DB status, or roll back to the last reviewed healthy SHA. Paid compute or database upgrades require authorization.

Free Render Postgres has no managed backups. Before the evaluation, make an encrypted off-instance `pg_dump` if permitted, using an authorized, temporarily allowlisted backup workstation. Rehearse restore on a separate disposable database and reapply restricted grants. At the end of December 23, confirm the expert has finished. Export retained evidence, remove unnecessary services and billing add-ons, revoke deployment keys, and delete or retain demo data according to the agreed policy.

## Blueprint and release rehearsal

[render.yaml](../../render.yaml) describes the existing single Docker service. Validate with
`render blueprints validate render.yaml` in an authorized workspace before any future sync.
The service uses the root build context, Docker entrypoint, assigned PORT and /health/ready.
The database stays external. Supply the existing restricted runtime connection via
ConnectionStrings__PostgreSQL and mount focus-key.xml as a secret file separately. Confirm
the existing service name, region and account before linking. Sync can create resources.
Keep automatic deploys disabled. See the [Blueprint specification](https://render.com/docs/blueprint-spec).

Dispatch from main with source_sha and deploy=false (default) to check ancestry, Dockerfile
and latest successful main push runs for that SHA. This job has no production environment or
Render key. For a separately authorized deployment, back up and review the EF migration
script, apply it as the migration owner and verify schema compatibility with both versions.
Only then set schema_ready=true. It records an operator decision. Require a reviewer on
production-render in GitHub settings. The deploy job checks the Render service hostname,
polls the deployment ID and checks the public SHA, liveness and readiness before the smoke
test. If a request times out, inspect Render history before retrying. Roll back to a
previously verified compatible SHA with the same checks. Keep data and schema intact.

## Monitoring and replica rehearsal

Run `python -B scripts/check-service-health.py https://focus-assistant-5rnu.onrender.com --sha SHA`
with the expected full SHA. Schedule on an independent host and route nonzero exit codes to
the operator. Confirm a second failure before paging during a cold start. Exit 1 means an
unhealthy response, revision mismatch or transport error. Exit 2 means invalid arguments.
No alert recipient is configured here. Keep JSON logs and optionally set
Observability__ExportOtlp=true with a trusted OTLP collector for HTTP metrics, traces,
database readiness failures and persisted activity counts. Inspect latency and error rates
per instance. Do not send credentials, user identifiers or request payloads to the collector.

For a disposable migrated loopback database set PGPORT, PGDATABASE (focus_test_ prefix),
PGUSER and PGPASSWORD privately. Build Focus.Api in Release, then run
`python -B scripts/check-local-replicas.py`. It starts two processes, creates a synthetic
account, verifies a token across them and simulates loss of the first process. Both use a
temporary common key directory. On Render, all instances need the same valid key material.
Coordinate rotation and pool sizes before scaling. Rate limits and the avatar cache are
process-local. Cache invalidation on one instance can leave stale values elsewhere until
expiry. The rehearsal covers token acceptance and availability, not cache coherence,
load capacity, key rotation or hosted autoscaling.
