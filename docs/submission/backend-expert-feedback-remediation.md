# Backend expert feedback remediation

The received score was **7/10**. The following entries prepare evidence for the Backend defense. Any change in grade is decided by the expert.

| Exact deduction | Before | Change and current status | Evidence |
|---|---|---|---|
| -1: No publicly accessible deployed resource. | Local Kestrel and PostgreSQL only | Prepared a separate same-origin Render image and managed PostgreSQL runbook. Public deployment remains outstanding pending provider access and verification. | [Cloud traceability](stage4-cloud.md), [runbook](../deployment/render.md) |
| -1: Only partial CI/CD automation. | Release gate required exact push runs that path filters could omit | Required checks run on main pushes. The Render workflow verifies the reviewed SHA, requests that exact commit, confirms the reported revision at the public edge and records a synthetic smoke result. The provider execution is still pending. | [Release gate](../../deployment/check-release-ci.sh), [Render workflow](../../.github/workflows/deploy-render.yml), [CI container smoke](../../deployment/test-render.sh) |
| -1: No asynchronous communication between services / caching / centralized alerting. | Frequent Agent snapshot calls read avatar preferences from PostgreSQL each time | Added bounded per-account server-side caching to `GET /api/v1/settings/avatar`, with 10-second absolute TTL, 512 entries and invalidation on the corresponding PUT. | [Cache](../../Focus.Api/Hosting/AvatarPreferenceCache.cs), [ownership and write regression](../../Focus.Api.IntegrationTests/AvatarPreferenceCacheTests.cs) |

The cache holds only immutable avatar preferences. Authentication and account isolation still run for every request. `private, no-store` keeps this authenticated data out of shared HTTP caches. Concurrent populate/write operations on a cache stripe are serialized. Failed or cancelled writes also discard the previous entry. External changes or a future multi-replica deployment can observe the old value for up to the process-local TTL. This matches the single-instance demo profile.

For the defense, show the cache regression and existing business-logic coverage. Once an approved real environment exists, also present the actual public URL, matching release SHA, Render deployment ID, Actions artifact and restart evidence using a synthetic account.

On December 3, 2026, the Release build passed without warnings, all 58 .NET unit tests passed, and 16 PostgreSQL integration tests passed, including the cache regression. The optional Unity player test was skipped. Coverlet measured 87.44% business-logic line coverage and 78.17% branch coverage. The [local deployment evidence](stage4-cloud.md#local-release-verification-on-december-3-2026) covers the container restart and synthetic persistence checks.
