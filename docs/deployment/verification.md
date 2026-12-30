# Deployment verification checklist

Record the UTC time, hostname, reviewed Git SHA, immutable API digest, Caddy image reference, latest applied EF migration, frontend asset SHA and reviewer network. Keep the output free of credentials, tokens and personal telemetry.

## Before rollout

- Confirm approved billing, region, hostname and operator access. Require SSH keys and restrict port 22 to the approved administrative source. Public ingress is ports 80 and 443, with HTTPS for API traffic.
- Confirm the latest Backend CI and Frontend CI succeeded for the reviewed SHA. Confirm the registry digest and the image revision label. Check the disk, runtime user, database socket permissions, key volume, and that no public listener exists for API port 8080 or PostgreSQL port 5432.
- Check syntax with `docker compose config --quiet`. Confirm the new database owner is the migration role and the runtime role has DML but no schema CREATE or migration-history write privileges.
- Verify an encrypted off-host backup and rehearse restore to a separate database or isolated server. Configure a rollback image and keep the previous SPA directory.

## From an external network

Require normal TLS certificate verification. Confirm the login page loads on the same public HTTPS origin, a direct SPA route returns the app shell, and both health endpoints return 200. Run the two-stage synthetic smoke with Python 3.10+ from the repository root. Create a fresh state file in a private directory. The file contains the synthetic account address and IDs. The password is entered interactively in both phases and stays outside the file.

```powershell
$origin = 'https://YOUR_APPROVED_HOSTNAME'
curl.exe --fail --silent --show-error --head "$origin/login"
curl.exe --fail --silent --show-error --head "$origin/sessions/new"
New-Item -ItemType Directory -Force artifacts | Out-Null
python scripts/smoke-public.py prepare $origin --state artifacts/production-smoke.json
```

The prepare phase checks HTTPS, liveness, readiness, registration/login, goal creation, activity consent, one synthetic aggregate, retry deduplication, session completion and readback of the goal and focus estimate.

Have the authorized operator record the API container's `StartedAt`, restart **only** the API, wait for readiness, and record the new value. Run this on the host using the `focus_compose` function from the [runbook](backend.md#roll-out-on-the-host). Plan a short maintenance window on a single-instance host.

```bash
docker inspect --format '{{.State.StartedAt}}' "$(focus_compose ps -q api)"
focus_compose restart api
focus_compose up -d --wait --wait-timeout 120 api proxy
docker inspect --format '{{.State.StartedAt}}' "$(focus_compose ps -q api)"
```

Then from the external workstation:

```powershell
python scripts/smoke-public.py verify $origin --state artifacts/production-smoke.json --cleanup
```

The verify phase checks both health endpoints, signs in again, and reads back the completed session, goal, aggregate and versioned estimate. `--cleanup` deletes only the disposable account after those checks succeed. Keep restart timestamps alongside the output. The script itself never restarts infrastructure. If preparation ran only partly, the state file records the synthetic email for cleanup through the application.

## Evidence boundaries

The reviewed checkpoint passed a Linux CI Docker build and development Compose health smoke. Local production-mode checks use an isolated PostgreSQL database and temporary TLS; deployment workflows and external network verification require an approved target. Record a production result only after the external test and restart evidence are available.

On November 23, 2026, production preparation passed the Compose configuration merge, Caddy 2.11.9 configuration validation, workflow syntax validation and ten PostgreSQL integration tests, including graceful host shutdown. The bootstrap created separate roles, applied all seven migrations, denied runtime schema CREATE and migration-history writes, and reported readiness under the runtime role. Both smoke phases passed over locally trusted HTTPS across a native API process restart. The fixture account was removed. A custom PostgreSQL dump restored to a separate disposable database with all seven migrations. Production container startup with the Linux Unix socket, GHCR publication, image OS vulnerability scanning, public certificate issuance and external smoke remain to be verified.
