#!/usr/bin/env bash
# Only for a disposable PostgreSQL fixture and local ports on a Linux Docker runner.
set -euo pipefail

connection=${FOCUS_RENDER_FIXTURE_CONNECTION:-}
[[ "$connection" =~ ^Host=127\.0\.0\.1\;Database=focus_test_[a-z0-9_]+\; ]]
[[ "${GITHUB_SHA:-}" =~ ^[a-f0-9]{40}$ ]]

work=$(mktemp -d)
cid=
key_api=
cleanup() {
    if [[ -n "$cid" ]]; then docker rm -f "$cid" >/dev/null || true; fi
    if [[ -n "$key_api" ]]; then
        kill "$key_api" 2>/dev/null || true
        wait "$key_api" 2>/dev/null || true
    fi
    rm -rf -- "$work"
}
trap cleanup EXIT

dll=Focus.Api/bin/Release/net10.0/Focus.Api.dll
export ConnectionStrings__PostgreSQL="$connection"
DOTNET_ENVIRONMENT=Contract dotnet "$dll" --migrate
mkdir -m 700 "$work/keys"
DOTNET_ENVIRONMENT=Development Authentication__KeyDirectory="$work/keys" \
    dotnet "$dll" --urls http://127.0.0.1:18083 > "$work/key-api.log" 2>&1 &
key_api=$!
for attempt in {1..30}; do
    if curl --fail --silent --max-time 2 http://127.0.0.1:18083/health/ready >/dev/null; then break; fi
    kill -0 "$key_api"
    sleep 1
done
shopt -s nullglob
keys=("$work"/keys/key-*.xml)
[[ "${#keys[@]}" == 1 ]]
chmod 644 "${keys[0]}"

docker build -f deployment/render.Dockerfile -t focus-render:ci .
docker run --rm --entrypoint caddy focus-render:ci validate --adapter caddyfile --config /etc/focus/Caddyfile.render
cid=$(docker run --detach --network host \
    --env ConnectionStrings__PostgreSQL --env PORT=18084 --env RENDER_GIT_COMMIT="$GITHUB_SHA" \
    --mount "type=bind,src=${keys[0]},dst=/etc/secrets/focus-key.xml,readonly" focus-render:ci)

base=http://127.0.0.1:18084
for attempt in {1..50}; do
    if curl --fail --silent --max-time 2 "$base/health/ready" >/dev/null; then break; fi
    [[ "$(docker inspect --format '{{.State.Running}}' "$cid")" == true ]]
    sleep 1
done
curl --fail --silent --show-error --max-time 10 "$base/health/ready" >/dev/null
curl --fail --silent --show-error --max-time 10 "$base/sessions" -o "$work/web.html"
grep -q '<title>Focus Assistant</title>' "$work/web.html"
[[ "$(curl --fail --silent --max-time 10 "$base/health/release")" == "$GITHUB_SHA" ]]
[[ "$(curl --silent --max-time 10 -o /dev/null -w '%{http_code}' "$base/api/v1/auth/me")" == 401 ]]
status=$(curl --silent --max-time 10 -o /dev/null -w '%{http_code}' "$base/api/docs")
[[ "$status" == 401 || "$status" == 404 ]]
echo 'PASS: Render-shaped container, same-origin SPA, production route, DB readiness and exact revision.'
