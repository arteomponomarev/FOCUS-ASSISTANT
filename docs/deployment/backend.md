# Production deployment runbook

The reviewed application checkpoint is `8cbe9bc66a3b0d08ed755ceb38647518f60ab692`. Its [Backend CI](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/45089569061) built the image and passed the migration, startup, liveness and readiness checks on Linux. Its [Frontend CI](https://github.com/arteomponomarev/FOCUS-ASSISTANT/actions/runs/45089569135) passed. Publish and deploy are separate manual workflows. There is no verified production URL.

## Recommended topology

One approved AMD64 Linux VM serves the compiled SPA and API through Caddy. PostgreSQL runs on the host with password-authenticated Unix sockets and no TCP listener. The [cost comparison](hosting.md) recommends a DigitalOcean Basic 2 GiB bundled Droplet. Use one DNS hostname and pin the backend by GHCR digest.

```mermaid
flowchart LR
    Browser[Browser or Windows Agent] -->|HTTPS 443| Proxy
    Runner[Reviewed GitHub Actions] -->|OCI commit tag and digest| Registry[GHCR]
    Registry -->|Approved digest| Api
    subgraph Host[Approved Linux host]
        Proxy[Caddy TLS] -->|Static files and SPA routes| Web[Immutable Vite assets]
        Proxy -->|Private Docker bridge :8080| Api[ASP.NET Core API]
        Api -->|Read-only socket mount and runtime role| Db[(PostgreSQL 17)]
        Job[One-shot EF migration] -->|Same socket and migration role| Db
        Api --> Keys[(Private Data Protection volume)]
        Proxy --> CaddyData[(Persistent TLS state)]
    end
    Db -->|Encrypted pg_dump| Backup[Off-host backup]
```

In production the API requires HTTPS for app routes and trusts forwarded headers from Caddy's fixed private IP `172.29.173.10`. The health probe uses loopback `127.0.0.1:8080`. Keep both allowed host entries, and change the Compose subnet, Caddy IP and trusted proxy together if they conflict with the host network. Publish only TCP 80/443 through Caddy and restricted SSH for operators. The same origin handles `/api/*`, `/health/*` and SPA routes. Leave `VITE_API_BASE_URL` unset for this topology. For a different frontend origin, build with an explicit HTTPS API origin and set the API CORS allowlist to the exact frontend origins. `FOCUS_API_ORIGIN` is only a Vite dev/preview proxy setting. [Frontend integration](../frontend/api-integration.md)

The API uses opaque bearer credentials with 15-minute access lifetime, rotating refresh credentials, an ownership boundary, and 20 authentication requests per minute per client IP on one API process. Test forwarder and rate-limit behavior at the public hostname. Keep request bodies and credentials out of deployment logs.

## Before running any production commands

1. Obtain owner approval for the hosting account, billing limit, region, DNS name, SSH key and deployment window. Reserve a dedicated host. Apply security updates, enable time synchronization and install [Docker Engine with Compose v2](https://docs.docker.com/engine/install/debian/) and PostgreSQL 17. Restrict operator access and firewall rules before adding DNS.
2. Review and merge the deployment preparation changes. Confirm the release SHA is on `main`, and that the latest Backend CI and Frontend CI passed for that SHA. For a release changing only integration or deployment files, dispatch Frontend CI manually so the SHA has a result.
3. Protect `container-registry` and, if used, the `production` GitHub environment with approved branches and reviewers. Publish using the existing workflow. It rechecks CI success for the selected SHA, builds with locked NuGet dependency inputs, labels the image with its source and revision, publishes the commit tag and prints the registry digest in the job summary. Image tags can move. Use the verified digest for deployment.

```bash
gh workflow run frontend-ci.yml --ref main --repo arteomponomarev/FOCUS-ASSISTANT
# Wait for both workflows to pass on the reviewed SHA.
gh workflow run publish-backend.yml --ref main -f publish=true --repo arteomponomarev/FOCUS-ASSISTANT
```

GHCR publication requires the repository workflow token's package-write permission. A private image also needs a scoped package-read credential on the host. Authenticate the host using a protected credential store or `docker login --password-stdin`, and choose package visibility explicitly. Do not send a token through a command argument or commit it. [GitHub Container registry](https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-container-registry)

## Bootstrap the new production database

Use a dedicated PostgreSQL 17 installation on the approved host. Debian 13 ships the [postgresql-17 package](https://packages.debian.org/trixie/postgresql-17). Inspect `pg_lsclusters` to confirm the cluster name and port. For the standard `17/main` installation on a fresh host:

```bash
sudo apt-get update
sudo apt-get install postgresql-17
sudoedit /etc/postgresql/17/main/conf.d/90-focus-local.conf
```

```ini
listen_addresses = ''
unix_socket_directories = '/var/run/postgresql'
password_encryption = 'scram-sha-256'
```

In `/etc/postgresql/17/main/pg_hba.conf`, add this line before the generic local peer rule. Preserve the local PostgreSQL administrator's peer rule. Apply the settings before continuing. [PostgreSQL client authentication](https://www.postgresql.org/docs/17/auth-pg-hba-conf.html)

```text
local   focus_production   focus_migrate,focus_runtime   scram-sha-256
```

```bash
sudo systemctl restart postgresql@17-main
sudo -u postgres psql -X -d postgres < deployment/bootstrap-postgres.sql
sudo -u postgres psql -X -d postgres
```

At the psql prompt, use unique generated passwords from the operator's secret store. The script creates an empty database and two disabled logins first. A bootstrap error is a reason to inspect the new cluster before retrying. There is no database drop or destructive cleanup step.

```sql
\password focus_migrate
\password focus_runtime
ALTER ROLE focus_migrate LOGIN;
ALTER ROLE focus_runtime LOGIN;
\q
```

The migration role owns the database and its schema objects. The runtime role can connect, use the schema and read/write the application tables. It does not have schema CREATE privileges. The runtime image runs as a numeric non-root UID. Confirm that UID can reach the socket via its directory and socket permissions. Authentication on the socket uses SCRAM. For a separately hosted database, use private networking and Npgsql `SSL Mode=VerifyFull` with the provider hostname and trusted CA instead of a local socket. [Npgsql connection parameters](https://www.npgsql.org/doc/connection-string-parameters)

## Prepare the release and configuration

On a workstation or trusted runner, check out the reviewed SHA. Build the React bundle from the locked dependencies. Use a clean checkout without production overrides inside the Vite source tree. Copy just `dist` to the host using SSH. Prepare a unique release path such as `/srv/focus/releases/<git-sha>/web`. Confirm the directory contains `index.html` and `assets/`, and give Caddy read access.

```bash
cd Focus.Web
npm ci
env -u VITE_API_BASE_URL npm run build
```

On the host, check out the same SHA. Store the [template](../../deployment/production.env.example) as `/etc/focus/production.env` with mode `0600` and owner restricted to the deployment operator. Enter values in a protected editor. Store the DDL credential separately in `/etc/focus/migration.env` with the same permissions. Keep both files outside Git and back them up through the secret store. Single-quote Compose DSNs if they contain interpolation characters. Use an Npgsql-safe password representation.

| Name | Scope |
| --- | --- |
| `FOCUS_PUBLIC_HOSTNAME` | Approved DNS hostname only. Caddy obtains public TLS and redirects HTTP to HTTPS. |
| `FOCUS_API_IMAGE` | `ghcr.io/arteomponomarev/focus-assistant-api@sha256:<reviewed-digest>` from the publish summary. |
| `FOCUS_PROXY_IMAGE` | Reviewed Caddy image reference. Pin a verified digest for production rollback. |
| `FOCUS_WEB_ROOT` | Absolute frontend release directory on the host. Single-host overlay only. |
| `FOCUS_DB_CONNECTION` | Runtime DSN. Local format `Host=/var/run/postgresql;Port=5432;Database=focus_production;Username=focus_runtime;Password=<secret>`. |
| `FOCUS_DB_MIGRATION_CONNECTION` | Migration-only DSN with the same socket/port/database and `Username=focus_migrate`. Inject it only for the migration job. |

The base Compose file maps the runtime DSN to `ConnectionStrings__PostgreSQL`, sets `ASPNETCORE_ENVIRONMENT=Production`, and sets `Authentication__KeyDirectory=/var/focus/keys` with a persistent named volume owned by the image user. Persist that volume across updates. Protect it and its backups using host permissions and approved encryption. If certificate encryption of Data Protection keys is required, mount an operator-provisioned PKCS#12 read-only in a private Compose override and set `Authentication__KeyEncryptionCertificatePath` and `Authentication__KeyEncryptionCertificatePassword` inside the API environment. Keep the old decryption certificate when rotating, or schedule an intentional token invalidation. A Docker administrator can inspect container configuration, so restrict Docker and host administrator access.

## Roll out on the host

From the release checkout, define a helper to consistently select the same Compose project and private environment. This manual host rollout reuses the published image and existing Compose file. The [single-host overlay](../../compose.production.single-host.yaml) mounts the socket and static site only into the services that need them.

```bash
focus_compose() {
  docker compose --env-file /etc/focus/production.env \
    -f compose.production.yaml -f compose.production.single-host.yaml "$@"
}

focus_compose config --quiet
focus_compose pull api proxy
git rev-parse HEAD
docker image inspect --format '{{index .Config.Labels "org.opencontainers.image.revision"}}' "$APPROVED_API_DIGEST"
docker image inspect --format '{{.Config.User}}' "$APPROVED_API_DIGEST"
```

Set `APPROVED_API_DIGEST` to the same complete image reference as `FOCUS_API_IMAGE`. Confirm the printed revision equals the checkout SHA and the image user is non-root. Run the approved image vulnerability scan against the pulled digest if available. Confirm DNS and that ports 80/443 reach the intended host. Back up any existing production data before applying an upgrade. Run exactly one migration job and wait for exit code 0 before starting or replacing the API. On the first rollout, remove runtime DML privileges from EF's migration history table after EF creates it.

```bash
focus_compose --env-file /etc/focus/migration.env --profile migration run --rm migrate
sudo -u postgres psql -X -v ON_ERROR_STOP=1 -d focus_production \
  -c 'REVOKE INSERT, UPDATE, DELETE ON TABLE "__EFMigrationsHistory" FROM focus_runtime;'
focus_compose up -d --wait --wait-timeout 120 api proxy
focus_compose ps
```

Use a shell that stops on errors, or run each command after the preceding command succeeds. PostgreSQL migrations are a dedicated job. Readiness checks pending migrations and connectivity via `/health/ready`. The Docker health probe targets that endpoint. The API and migration containers have capabilities dropped and new privileges disabled. The API emits structured JSON, Compose bounds local log retention, and the API container has a 40-second stop grace period. Verify the HTTPS UI, health and persisted workflow from a different network using the [external checklist](verification.md).

The existing [deploy workflow](../../.github/workflows/deploy-backend.yml) supports base Compose with an external private PostgreSQL instance. It checks the digest and revision, applies migrations, waits for startup, and checks both HTTPS health endpoints. It requires a protected environment, a reviewed Linux runner labeled `focus-production`, `FOCUS_PUBLIC_HOSTNAME` and the production `FOCUS_PROXY_IMAGE` as variables, DSNs as environment secrets, and registry access. Keep a host runner isolated from untrusted jobs. The recommended single-host route uses the approved manual host rollout above and needs no self-hosted GitHub runner.

## Recovery, rollback and operations

- Before updates, save the previous API digest, frontend release path, Caddy reference and last applied migration. Use `pg_dump --format=custom` for `focus_production`, verify the archive with `pg_restore --list`, keep an encrypted off-host copy and rehearse restore on a separate target. Do not count a VM snapshot or archive listing as a completed restore test.
- Back up the private Data Protection volume and its decryption material separately. Preserve the Caddy data volume and backup policy. Rotate database passwords through the protected operator workflow and recreate the affected API with the updated secret. Remove or revoke old registry credentials after the new pull path works.
- If migration exits non-zero, halt rollout and record the database state. Keep or return to the previous image and frontend only when the applied schema remains compatible. If it is incompatible, prefer a reviewed forward fix. When a restore is needed, restore to a separately provisioned database after explicit approval and validate before switching the runtime DSN. Historical down migrations may destroy data.
- Pay attention to disk usage, readiness failures and 5xx rates. Review log retention and backup age. Use an approved private sink for logs or OTLP. See [observability](observability.md).

For example, on the host, write the backup to an approved private directory on encrypted storage. A copy should be sent to the approved off-host backup location, with checksum verification and access controls.

```bash
umask 077
backup="/srv/focus/backups/focus_production-$(date -u +%Y%m%dT%H%M%SZ).dump"
sudo -u postgres pg_dump --format=custom --dbname=focus_production > "$backup"
pg_restore --list "$backup" >/dev/null
sha256sum "$backup"
```

On a separate recovery host or disposable PostgreSQL cluster with the expected roles configured, restore into a new database. Check migration history and the synthetic workflow before considering any production DSN change.

```bash
sudo -u postgres createdb --owner=focus_migrate focus_restore_check
sudo -u postgres pg_restore --exit-on-error --no-owner --role=focus_migrate \
  --dbname=focus_restore_check < "$backup"
```

## Local Compose

Use the normal development Compose file for local demos. It requires a generated `FOCUS_POSTGRES_PASSWORD` and binds the API to loopback. The one-shot migration job starts after the database and must complete before the API becomes ready.

```powershell
docker compose config --quiet
docker compose up --build -d
Invoke-RestMethod http://127.0.0.1:8080/health/ready
```
