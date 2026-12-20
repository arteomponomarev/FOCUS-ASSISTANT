# Windows 0.3.0 release candidate verification

The local candidate was built from the working tree based on `3a1a3a505f21b37c38330073bd4159c22a998625`. Its `release.json` records that the tree contained changes. The ZIP is a local review candidate. Public distribution and the Render upgrade require a reviewed clean commit and approval.

The verified local output is `artifacts/desktop-release-0.3.0-final/FocusAssistant-0.3.0-win-x64.zip` with 174,941,335 bytes. The SHA-256 is `072e2cf46eed744901b1763663b396d747b1849a5516c5385c1507834cc3de83`.

## What was exercised

| Area | Local verification |
|---|---|
| Backend | 62 unit tests passed. Business-logic coverage was 87.82% lines and 79.00% branches. The 80% line gate passed. |
| PostgreSQL and API | 17 integration tests passed. The optional visual test was skipped in that run and passed separately. The appearance test seeded a row under the previous schema, applied the ninth migration, checked account isolation and stale revisions, and re-read data after reopening the host. |
| OpenAPI | Development runtime contract matched the checked-in OpenAPI 3.1.1 document. All 44 operations, 17 request examples, 39 success examples and 202 errors passed the documentation gate. TypeScript generation was checked. |
| Desktop | 22 tests passed using an isolated PostgreSQL instance. Includes foreground command serialization and no global Busy transition when a background read starts, settings distribution through the IPC, and the Open Desktop command. |
| Web | Production Vite build, TypeScript, ESLint, Prettier and 31 Vitest tests passed. Six default Playwright tests, three QA tests, two Agent synchronization tests and one zoom test passed. The download test mocks release metadata, including a missing release, and checks mobile reflow at 320 CSS pixels. |
| Unity | The Windows Player built with Unity 6000.6.2f1. Captured Full, Compact and Minimal at native bounds 400×478, 290×104 and 168×60 at 96 DPI. The same Player window passed Full → Compact → Full, transparency and corner click-through checks. The optional visual fixture passed with nine rendered session cues and light, dark and custom palettes. |
| Vision and ML | Seven Vision tests passed with the embedded Python and synthetic frames. Four existing ML tests passed. |
| Portable runtime | Verified ZIP SHA-256, .NET startup, Python imports and runtime paths after extraction to a different directory with spaces. Scanned the archive entry names for local settings, calibration, logs and private key containers. |
| Packaging CI | The manual packaging workflow passed actionlint. No remote Windows runner execution was performed. |

The physical camera, a fresh Windows 11 installation without development tools, other Windows DPI values, two physical monitors and production appearance synchronization remain manual checks. Docker could not be built because the local daemon was unavailable. The test database did not connect to production.

## Diploma evidence

| Area | Evidence from this change |
|---|---|
| Business Analysis | A visitor can find and evaluate the Windows download. A signed-in user can keep one appearance across clients and choose a compact workspace companion. See [distribution](distribution.md) and [desktop workflows](README.md). |
| Backend | The existing settings service and ownership boundary implement appearance, contrast validation and conflict handling. The business-logic coverage remains above the diploma threshold. |
| Frontend and Adaptive UI | React and RTK Query remain in place. The download entry integrates with public and authenticated navigation. Browser verification covers mobile, tablet, desktop, zoom and automated accessibility checks. |
| Database | The [ninth migration](../database/data-dictionary.md) extends the existing OLTP preference row. Windows clients use the API. |
| API Documentation | The [versioned contract](../api/openapi.json) and [coverage index](../api/operation-coverage.md) describe appearance, validation and revisions. |
| CI/CD and Cloud | The [packaging workflow](../../.github/workflows/package-desktop.yml) creates artifacts on a licensed Windows runner. The prepared release procedure publishes assets to GitHub Releases instead of the web container. Remote packaging and Render deployment were not executed. |
| ML | The existing experiment passed its regression tests. Focus Engine still runs its rule-based evaluation during sessions. |

See the [distribution and approval sequence](distribution.md) before publishing.
