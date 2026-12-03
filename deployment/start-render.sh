#!/usr/bin/env bash
set -euo pipefail

port=${PORT:-10000}
key=${FOCUS_KEY_FILE:-/etc/secrets/focus-key.xml}
sha=${RENDER_GIT_COMMIT:-unknown}
if ! [[ "$port" =~ ^[1-9][0-9]{3,4}$ && "$port" != 8080 ]] || ((port > 65535)); then
    echo 'PORT must be a nonprivileged port distinct from Kestrel 8080.' >&2
    exit 2
fi
if ! [[ "$sha" == unknown || "$sha" =~ ^[a-f0-9]{40}$ ]]; then
    echo 'Invalid Render release SHA.' >&2
    exit 2
fi
if [[ -z "${ConnectionStrings__PostgreSQL:-}" || ! -s "$key" ]]; then
    echo 'The runtime database connection and mounted focus-key.xml are required.' >&2
    exit 2
fi

umask 077
install -m 0600 "$key" /var/focus/keys/bootstrap.xml

api=
proxy=
stop() {
    if [[ -n "$api" ]]; then kill -TERM "$api" 2>/dev/null || true; fi
    if [[ -n "$proxy" ]]; then kill -TERM "$proxy" 2>/dev/null || true; fi
    wait || true
}
trap stop EXIT
trap 'exit 143' TERM
trap 'exit 130' INT
dotnet Focus.Api.dll &
api=$!
env -u ConnectionStrings__PostgreSQL caddy run --config /etc/focus/Caddyfile.render --adapter caddyfile &
proxy=$!
wait -n "$api" "$proxy"
