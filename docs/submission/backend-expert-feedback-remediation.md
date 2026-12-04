# Backend expert feedback remediation

The received score was **7/10**. The following entries prepare evidence for the Backend defense. Any change in grade is decided by the expert.

| Exact deduction | Before | Change and current status | Evidence |
|---|---|---|---|
| -1: No publicly accessible deployed resource. | Local Kestrel and PostgreSQL only | The same-origin Render service is LIVE on the reviewed release. Chromium rendered the public React login, health checks passed, and an HTTPS smoke verified authentication and persisted session data against Render-managed PostgreSQL. | [Public application](https://focus-assistant-5rnu.onrender.com), [Cloud evidence](stage4-cloud.md) |
| -1: Only partial CI/CD automation. | Release gate required exact push runs that path filters could omit | Required pushes run exact-SHA checks. The reviewed source was deployed through the Render API and its revision verified externally. CD validates the target before sending the deploy request and keeps the accepted deployment ID if a later check fails. The first GitHub CD production run still needs the scoped environment secret. | [CI/CD evidence](stage4-cicd.md), [Render workflow](../../.github/workflows/deploy-render.yml), [CI container smoke](../../deployment/test-render.sh) |
| -1: No asynchronous communication between services / caching / centralized alerting. | Frequent Agent snapshot calls read avatar preferences from PostgreSQL each time | Added bounded per-account server-side caching to `GET /api/v1/settings/avatar`, with 10-second absolute TTL, 512 entries and invalidation on the corresponding PUT. | [Cache](../../Focus.Api/Hosting/AvatarPreferenceCache.cs), [ownership and write regression](../../Focus.Api.IntegrationTests/AvatarPreferenceCacheTests.cs) |

The cache holds only immutable avatar preferences. Authentication and account isolation still run for every request. `private, no-store` keeps this authenticated data out of shared HTTP caches. Concurrent populate/write operations on a cache stripe are serialized. Failed or cancelled writes also discard the previous entry. External changes or a future multi-replica deployment can observe the old value for up to the process-local TTL. This matches the single-instance demo profile.

For the defense, show the cache regression, business-logic coverage, public URL and matching Render deployment evidence. Add a GitHub CD run ID and smoke artifact after the first successful workflow dispatch.

On December 3, 2026, the Release build passed without warnings, all 58 .NET unit tests passed, and 16 PostgreSQL integration tests passed, including the cache regression. The optional Unity player test was skipped. Coverlet measured 87.44% business-logic line coverage and 78.17% branch coverage. The [local deployment evidence](stage4-cloud.md#local-release-verification-on-december-3-2026) covers the container restart and synthetic persistence checks.
