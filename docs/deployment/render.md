# Render deployment runbook

The prepared deployment uses a single Git-connected Render Docker Web Service and a separate, same-region Render-managed PostgreSQL instance. Render owns public TLS on the service's `.onrender.com` hostname. Caddy serves the React build, and the same origin sends API requests to Kestrel on port 8080 on the container loopback. Keep the Render service's public HTTP port at its assigned `PORT` (10000 by default). This container assumes Render's HTTPS enforcement at the network edge. The API trusts only its loopback proxy. Caddy replaces forwarded scheme and IP values before calling Kestrel. The authentication limiter therefore sees the Render edge addresses, which may be shared by multiple visitors. Windows capture, Unity and physical webcam processing remain local.

## Plan selection

| Option | Planning cost | Decision |
|---|---:|---|
| Render Free Web Service + Free Postgres | $0 for the two free instances within included quotas | Selected path if the owner can provision a free account. Idle spin-down after 15 min and typical wake of about one minute. Free Postgres expires 30 days after creation, allows 1 GB and has no backups. This tier cannot guarantee availability without cold starts. |
| Render Starter + Free Postgres | $7/month list price plus possible usage charges | Same deployment after owner approval. Paid compute avoids idle spin-down. The free database still expires and can have maintenance interruptions. |
| Heroku Basic + Essential-0 | $7 + $5/month list prices | Basic has 512 MB RAM. Consider only after verifying active Student Pack credit and account eligibility. GitHub lists $13/month credit for 24 months. Excess charges are possible and no credit has been confirmed here. |
| DigitalOcean Droplet + Managed PostgreSQL | Basic 1 GiB Droplet around $6/month plus managed database from $15/month | [Existing separate delivery path](managed-cloud.md). Requires spending approval, a public host setup and managed database access. |

[Render free constraints](https://render.com/docs/free) · [Render Docker pricing](https://render.com/hosting/docker) · [Heroku pricing](https://www.heroku.com/pricing/) · [Student credit](https://education.github.com/pack) · [DigitalOcean Droplets](https://www.digitalocean.com/pricing/droplets) · [Managed databases](https://www.digitalocean.com/pricing/managed-databases)

## Owner provisioning walkthrough

Wait for the reviewed `main` SHA to pass Backend, Frontend and Vision CI before creating the web service. Render can start a first build during service creation. Keep automatic deployments off for subsequent releases.

1. Sign in to Render and authorize the GitHub connection for this repository. Confirm your dashboard's actual Free quotas and expected charges. Stop before accepting any paid resource without approval. Use an isolated academic demo account and only synthetic sessions.
2. Create one **Free Render Postgres 17** database with database name `focus_production`. Record its exact region, creation and expiration dates and instance ID. Remove the default `0.0.0.0/0` access rule. Temporarily allow only your administration IP (`/32` for IPv4). Use the database's full **external** hostname for certificate and hostname verification. Use a current OS trust store with Npgsql. For libpq 16+ use `sslrootcert=system` and `sslmode=verify-full`. Prefer the external hostname here because Render documents self-signed certificates on the internal connection and it does not support hostname verification there. [Render networking and certificates](https://render.com/docs/postgresql-creating-connecting)
3. Use your SQL client or psql as the provider database owner in that database. Create two independent logins, `focus_migrate` and `focus_runtime`, with no admin attributes or membership. Use interactive psql `\password focus_migrate` and `\password focus_runtime` to set generated passwords. Never place passwords in a command argument or shell history. Run [bootstrap-managed.sql](../../deployment/bootstrap-managed.sql) with `\i deployment/bootstrap-managed.sql` as the owner. Stop and diagnose if the provider refuses the required grants. Provisioning roles against Render has not been exercised. Use an operator-supplied password manager or a protected libpq service profile for administration.
4. Build the **reviewed commit** in Release locally. In the migration process environment only, set `ConnectionStrings__PostgreSQL` using migrator credentials. Use the same external host and `SSL Mode=VerifyFull;Maximum Pool Size=2`. Execute the reviewed schema and then the grant script through the migrator SQL session. Run [check-managed-runtime.sql](../../deployment/check-managed-runtime.sql) through the runtime role before creating or releasing the web service. Apply new migrations in a separate reviewed change. Free web instances do not support pre-deploy commands or one-off jobs.

   ```powershell
   dotnet restore 'FOCUS ASSISTANT.slnx' --locked-mode
   dotnet build Focus.Api -c Release --no-restore -warnaserror
   # Set the migrator connection securely in this process before running this.
   dotnet .\Focus.Api\bin\Release\net10.0\Focus.Api.dll --migrate
   Remove-Item Env:ConnectionStrings__PostgreSQL
   ```

   In psql as the migration role, run `\i deployment/grant-managed-runtime.sql`. As runtime, run `\i deployment/check-managed-runtime.sql`. See [existing role and verification instructions](managed-cloud.md).

5. Generate a fresh Data Protection key in a new private directory on the operator's Windows machine. This repository's Development API automatically initializes the ring on startup when pointed at that directory. The placeholder connection below is only a local configuration string to satisfy startup validation. No database or login request is needed to initialize the ring. Stop the process with Ctrl+C after startup. Upload the generated **key XML content** to a Render Secret File named `focus-key.xml`, never to Git or chat.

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

6. Create a Git-connected **Free Docker Web Service**, linked to `main`, using the repository root and Dockerfile path `./deployment/render.Dockerfile`. Use the database region. Turn **Auto-Deploy Off**, add the secret file and set health check path `/health/ready`. Render may attempt a build during provisioning. Publish only a reviewed commit and use the explicit workflow below for auditable deployment. Collect the service's documented outbound CIDRs from **Connect → Outbound**, add only those ranges to the database allowlist, and remove temporary admin access when done. The ranges may be shared by other Render customers. PostgreSQL authentication and full TLS verification remain required. Do not leave a public database admin UI or allow an unrestricted CIDR.
7. Set the Render Web Service secret environment variable `ConnectionStrings__PostgreSQL` with the runtime role only. On the full external hostname use an Npgsql connection string with `Host`, `Port`, `Database`, `Username`, `Password`, `SSL Mode=VerifyFull` and `Maximum Pool Size=8`. Use the provider's actual values. Leave CORS origins unset for the same-origin frontend. Leave both environment settings at Production. Set GitHub environment `production-render` with protection where available, a Render API key in `RENDER_API_KEY`, and variables `RENDER_SERVICE_ID` and `RENDER_PUBLIC_HOST` (hostname only). Disable Render automatic deployments. A Render API key can be broad, so restrict access and revoke it after evaluation.
8. After exact-SHA Backend, Frontend and Vision CI pass, dispatch [Deploy reviewed Render release](../../.github/workflows/deploy-render.yml) from `main` with the full SHA and `deploy=true`. The workflow requests that SHA, waits for Render to mark it live, verifies the reported commit and compares it with public `/health/release`. It checks React and exercises the API over verified public HTTPS using a synthetic account. Logs and an evidence artifact record the result. For rollback, dispatch with a previously healthy, green SHA containing the Render profile. Check EF schema compatibility first and do not downgrade a database manually. A failed readiness gate means diagnose DB permissions, certificates, deployment logs or migration state before retrying.

## Public verification and persistence

Record the actual URL, service and database IDs, region, deployed SHA, deploy ID, UTC timestamp, Actions run and public health results. From outside Render, open the React app and check HTTPS, JSON login, protected requests and error redaction. Select a cold browser tab to understand the free-tier startup delay. Workflow evidence covers one deployed version. Verify persistence across a **separate operator-controlled Render Restart Service** with a throwaway account:

```powershell
python -B scripts/smoke-managed.py prepare $origin --state artifacts/stage4/render-smoke.json --vision
# Restart the same revision in Render. Wait for healthy status and matching /health/release.
python -B scripts/smoke-managed.py verify $origin --state artifacts/stage4/render-smoke.json --cleanup
```

Use the same generated synthetic password at both hidden prompts. Those commands verify auth, sessions, goals, synthetic telemetry, analytics, persistence and deletion. The state file contains synthetic identifiers and stays outside Git.

## December 11–23 operations

Create Free Postgres on or after December 3 and record the actual provider expiration. A database created December 3 normally reaches day 30 on January 2. Verify expiration is later than December 23 in the dashboard. Review workspace Free hours, storage, bandwidth and build-minute budget. Open the public application and probe `/health/ready` before evaluation, and make reasonable operational spot checks during the window. Allow a cold start and retry once. Follow the provider's policy for any monitoring, and avoid synthetic keep-alive traffic. Enable only approved notification destinations. If availability becomes a problem, inspect Render events and DB status, or roll back to the last reviewed healthy SHA. Paid compute or database upgrades require authorization.

Free Render Postgres has no managed backups. Before the evaluation, make an encrypted off-instance `pg_dump` if permitted, using an authorized, temporarily allowlisted backup workstation. Rehearse restore on a separate disposable database and reapply restricted grants. At the end of December 23, confirm the expert has finished. Export retained evidence, remove unnecessary services and billing add-ons, revoke deployment keys, and delete or retain demo data according to the agreed policy.
