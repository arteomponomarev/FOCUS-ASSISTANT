"""Read-only availability check. Exit 1 for an alert, 2 for invalid arguments."""
import argparse
import re
import sys
import time
from urllib.error import HTTPError, URLError
from urllib.request import HTTPRedirectHandler, build_opener


class NoRedirects(HTTPRedirectHandler):
    def redirect_request(self, *args):
        return None


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("origin")
    parser.add_argument("--sha")
    args = parser.parse_args()
    if not re.fullmatch(r"https://[a-zA-Z0-9.-]+|http://127\.0\.0\.1:[0-9]{1,5}", args.origin):
        parser.error("Use an HTTPS hostname or a loopback address with port.")
    if args.sha and not re.fullmatch("[0-9a-f]{40}", args.sha):
        parser.error("Expected a complete Git SHA.")
    client = build_opener(NoRedirects())
    failed = False
    for probe in ["live", "ready"] + (["release"] if args.sha else []):
        start = time.monotonic()
        try:
            with client.open(args.origin + "/health/" + probe, timeout=30) as reply:
                expected = args.sha if probe == "release" else "Healthy"
                ok = reply.status == 200 and reply.read(128).strip() == expected.encode()
                status = str(reply.status)
        except HTTPError as error:
            error.close()
            ok, status = False, str(error.code)
        except (URLError, OSError, ValueError):
            ok, status = False, "transport"
        elapsed = (time.monotonic() - start) * 1000
        print(f"{probe} {'OK' if ok else 'ALERT'} {status} {elapsed:.0f} ms")
        failed |= not ok
    return int(failed)


if __name__ == "__main__":
    sys.exit(main())
