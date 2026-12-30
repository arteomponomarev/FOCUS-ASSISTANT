"""Run against a migrated disposable PostgreSQL database on loopback only."""
import os
from pathlib import Path
import secrets
import socket
import subprocess
import sys
import tempfile
import time
from uuid import uuid4

from importlib.util import module_from_spec, spec_from_file_location

HERE = Path(__file__).resolve().parent
spec = spec_from_file_location("smoke_managed", HERE / "smoke-managed.py")
smoke = module_from_spec(spec)
spec.loader.exec_module(smoke)


def start(api, env, processes):
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        url = f"http://127.0.0.1:{sock.getsockname()[1]}"
    proc = subprocess.Popen(["dotnet", str(api)], cwd=api.parent,
                            env=dict(env, ASPNETCORE_URLS=url),
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    processes.append(proc)
    instance = smoke.Api(url)
    for _ in range(60):
        if proc.poll() is not None:
            raise SystemExit("Local API failed to start.")
        try:
            instance.health()
            return instance
        except smoke.SmokeFailure:
            time.sleep(.25)
    raise SystemExit("Local API did not become ready.")


def probe(instance, expected):
    result = subprocess.run([sys.executable, "-B", str(HERE / "check-service-health.py"),
                             instance.origin], timeout=15)
    if result.returncode != expected:
        raise SystemExit("Unexpected monitoring result.")


def main():
    port = int(os.environ["PGPORT"])
    database = os.environ["PGDATABASE"]
    if not database.startswith("focus_test_"):
        raise SystemExit("A disposable focus_test_ database is required.")
    connection = (f"Host=127.0.0.1;Port={port};Database={database};"
                  f"Username={os.environ['PGUSER']};Password={os.environ['PGPASSWORD']}")
    api = HERE.parent / "Focus.Api/bin/Release/net10.0/Focus.Api.dll"
    processes = []
    with tempfile.TemporaryDirectory() as keys:
        env = dict(os.environ, ASPNETCORE_ENVIRONMENT="Contract", DOTNET_ENVIRONMENT="Contract",
                   ConnectionStrings__PostgreSQL=connection, Authentication__KeyDirectory=keys)
        try:
            first = start(api, env, processes)
            credentials = {"email": f"replica-{uuid4().hex}@example.invalid",
                           "password": secrets.token_hex(18) + "Aa1!"}
            first.call("POST", "/api/v1/auth/register", 201, credentials | {"displayName": "Local replica"})
            first.login(credentials)
            second = start(api, env, processes)
            second.token = first.token
            second.call("GET", "/api/v1/auth/me", 200)
            print("Cross-instance token accepted.", flush=True)
            probe(first, 0)
            processes[0].terminate()
            processes[0].wait(timeout=10)
            probe(first, 1)
            probe(second, 0)
            second.call("GET", "/api/v1/auth/me", 200)
            print("Second instance still accepts the token after first stops.")
        finally:
            for proc in processes:
                proc.terminate()
                proc.wait(timeout=10)


if __name__ == "__main__":
    main()
