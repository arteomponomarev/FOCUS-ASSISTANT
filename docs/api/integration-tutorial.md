# Integration tutorial

For actual Windows collection, see the [Windows Agent guide](../agent/windows-setup.md).
The Agent checks account privacy and the owned session timeline before recording.
It sends pending items through the existing activity batch operation. Each item UUID
survives retry and restart. The API generates each estimate in the same transaction
and accepts new records only within 24 hours of their interval end. A late partial
aggregate must still fall inside the recorded session and consent boundaries.

For POST /api/v1/sessions/{id}/activity/batch, send website only for a matching Chrome
or Edge site rule such as site:youtube.com. The activity item carries youtube.com without
the prefix, path, query or fragment. The site rule takes precedence over the browser.
With separate camera consent, screenGazeMs counts milliseconds with a detected face and
estimated screen-directed gaze within that interval. Omit unavailable measurements.
Zero represents an observed zero. GET /api/v1/sessions/{id}/activity returns both optional
fields. Reading estimates sustained screen-directed gaze during allowed activity without
input. It does not establish comprehension. Confirm server support before upgrading Agents.

On a disposable session, test the following cases with fresh client event IDs.

| Input | Expected behavior |
|---|---|
| Allowed Chrome with a matching site:youtube.com distraction rule | Send website as youtube.com. Check the site classification in the activity result. |
| Desktop interval with screenGazeMs and no camera permission | Expect HTTP 403. Recheck privacy before collecting again. |
| Allowed reading interval with camera consent | Send the measured gaze time within the interval. Check the estimate against the rule thresholds. Retry the identical batch with the same client event ID and verify duplicate acknowledgement without additional activity. |

Start the development API as described in [Getting started](getting-started.md).
Use a disposable environment to run the included PowerShell script. Set
`FOCUS_DEMO_PASSWORD` to a synthetic passphrase of at least 12 characters. It will be
kept in the process environment and will not be printed.

```powershell
./scripts/demo-backend.ps1 -BaseUri http://127.0.0.1:8080
```

The script exercises the real API:

1. Register a unique example account and exchange its sign-in credentials for a token.
2. Explicitly enable telemetry consent.
3. Create a planned session and add a goal.
4. Start the session and send a completed activity interval.
5. Retry the same client event ID and assert that it is reported as a duplicate.
6. Complete the session with separate concentration and productivity ratings and a goal outcome.
7. Read session details, history, estimates, timeline, and analytics.
8. Revoke the credentials by logging out.

The activity input is a synthetic fixture. Output derived from that fixture can validate
the workflow and cannot serve as research evidence. In a real deployment, upload only
privacy-minimized aggregates captured by the Agent with consent.

Telemetry requests accept 1–100 records. Generate each UUID once at capture time and
retain it across retries. IDs are scoped to a session. Reusing an ID with different
normalized data returns 409. Every batch is atomic with its classifications.
Use UTC timestamps and omit process name when it is unavailable or inappropriate.
Choose capture windows that fit entirely within the session. Desktop intervals
may fit inside one recorded pause. Camera intervals must fall in active time.
For the optional Vision step, enable camera consent separately with
`PATCH /api/v1/settings/privacy`, use the mixed-stream JSON example in
[OpenAPI](openapi.json) with fresh UUIDs and timestamps inside the live fixture
session, then query `GET /api/v1/sessions/{id}/vision`. Its observation totals
are separate from desktop counts. For exact synthetic reproduction of these
steps and contract examples see the [capture commands](contract-guide.md#change-protocol).
