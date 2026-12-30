# Focus Assistant frontend release candidate QA

Independent verification used Windows, Node 22.20, .NET SDK 10.0.401, PostgreSQL 17, Google Chrome and Playwright Chromium. The browser suites used synthetic users and dedicated migrated databases. The repository's backend source, schema and OpenAPI contract remained unchanged.

## Quality gate

| Check | Status | Result |
| --- | --- | --- |
| TypeScript, ESLint, Prettier | PASS | Strict typecheck and configured rules passed. |
| Vitest | PASS | 25 passed, 0 failed, 0 skipped. |
| Playwright | PASS | Four main workflows, three QA regressions and one native zoom test. Eight passed, zero failed, skipped or flaky. |
| Vite Release assets | PASS | 373.75 kB entry JavaScript, 119.71 kB gzip. CSS 16.83 kB, 4.71 kB gzip. |
| Dependency audit | PASS | npm reported zero vulnerabilities at execution time. |
| .NET regression | PASS | 29 backend tests and nine API integration tests. Zero failed or skipped. |
| Contract checks | PASS | 41 HTTP operations on 30 paths. Runtime OpenAPI matches the checked-in document; generated TypeScript matches it. |
| Frontend workflow syntax | PASS | Local actionlint passed. |
| Hosted CI and external deployment | NOT VERIFIED | Local release candidate only. |

## Findings and repairs

| Finding | Verification and fix |
| --- | --- |
| The Overview could show pre-completion totals while its response was pending. | The new E2E test forced a pause before forwarding a real summary request. The old bundle showed the cached totals and failed the loading-state assertion. Session writes now evict inactive session and analytics queries and invalidate active queries through `src/features/sessions/data.ts`. |
| Visiting a new route could retain the prior page's scroll position. | The old mobile screenshot on page 4 of the design PDF started below the header. `src/app/layout.tsx` now resets scroll on a pathname change before focusing the main landmark. Search-parameter edits keep the current scroll position. A browser regression verifies that the Settings heading is visible after navigating from scrolled Analytics. |
| Offline queries could remain pending indefinitely; default mutation scheduling could pause writes for later delivery. | A default TanStack Query observer reproduced the `paused / pending` state offline. `src/app/query.ts` allows the request to report its normalized failure immediately and disables retry while offline. The browser regression disconnects History, observes the alert, reconnects and retries successfully. Writes retain the existing no-retry policy. |
| The date parser silently converted invalid calendar input such as February 30 into a March date. | `src/ui/format.ts` now checks the date format, calendar round trip and SQL-compatible year boundaries before serializing. Tests cover invalid inputs, leap day, reversed ranges and the exclusive end at the following local midnight. |
| Loading Dashboard and Analytics displaced already rendered sections. | Lighthouse attributed shifts to the activity panels on Dashboard and Period totals on Analytics. Dashboard holds dependent panels behind the summary loading state. Analytics presents report sections together after its two parallel reads settle. Browser regressions delay actual responses and verify that the displaced sections stay hidden until their inputs arrive. |

Vite emitted two Rollup annotation warnings from the locked Zod package. The comments in Zod's `core/regexes.js` and `core/util.js` mention `@__PURE__` in prose at positions Rollup cannot treat as annotations. Rollup removes those comments and completes the build. The Zod dependency and compiler behavior were kept intact.

## Functional and security evidence

- Browser tests used the actual .NET service and PostgreSQL for registration, invalid login, logout, protected routes, rotation, revocation, reload and persisted profile/password changes.
- The frontend refresh test advanced the browser clock to the expiry window and observed a real token rotation. It then revoked the login on the server and verified the redirect. Backend integration tests independently exercised a genuinely expired server credential.
- The real session flow covered multiple goals, start, pause, resume, ratings, reflection, completion, paginated history, sort and status filters. QA verified empty and populated states, a date query and fresh dashboard totals after completion.
- Settings tests persisted work profiles and rules, Pomodoro, avatar and privacy preferences, then exercised export and deletion of a disposable account.
- Code review found text rendered through React components and no use of raw HTML insertion. Credentials remain in browser memory, logout and revocation clear query state, and the theme is the only localStorage key observed in the login workflow. Logs omit payloads.
- Tests cover 400, 401, 403, 404, 409, 415, 429 and 500 error classification, cancellation and the timeout branch. The disconnection test uses a real browser offline state; timeout is unit-tested with an aborted signal.

## Responsive UI, accessibility and PDF

- Layout and navigation passed at 320, 375, 390, 430, 768, 844, 1024, 1440 and 1920 CSS px and three additional widths. The suite included both orientations. Chromium browser zoom passed at 125%, 150% and 200%.
- The 32 captures under `artifacts/frontend-qa/screens/` show the nine major screens in both themes at 390px, additional viewport sizes and the active session at 844×390. The browser audit measured primary touch targets at 390px. Form and chart controls were checked on the rendered routes.
- The WCAG 2.0/2.1 A/AA axe checks returned no violations for the sampled routes in either theme, including the finish dialog. Keyboard checks covered visible focus, Enter, Tab containment and Escape focus restoration. Reduced-motion emulation was exercised. Full WCAG 2.1 AA remains PARTIAL. Physical devices, screen readers, mobile keyboards and non-Chromium layout remain NOT VERIFIED.
- [Adaptive UI PDF](../design/focus-assistant-adaptive-ui.pdf) was regenerated from 15 current browser captures after fixing the mobile scroll defect. Its six pages include the component states, typography and color sheet, and five screens at mobile, tablet and desktop sizes. A PDF renderer opened and rendered all six pages.
- [Design references](../design/design-system.md) and [responsive audit](../design/responsive-audit.md) describe the shipped tokens and layouts.

## Performance

Lighthouse 12.8.2 ran in headless Chrome against the production Vite assets and the isolated API. Login used Navigation mode. Signed-in routes used Timespan for the SPA transitions and Snapshot for the rendered accessibility checks. Timespan scores describe the measured transition. [Lighthouse User Flows](https://github.com/GoogleChrome/lighthouse/blob/main/docs/user-flows.md)

| Route | Mobile Performance | Desktop Performance | Mobile / desktop Accessibility |
| --- | ---: | ---: | ---: |
| Login, Navigation | 96 | 100 | 100 / 100 |
| Dashboard, Timespan and Snapshot | 100 | 100 | 100 / 100 |
| Sessions, Timespan and Snapshot | 100 | 100 | 100 / 100 |
| Analytics, Timespan and Snapshot | 100 | 100 | 100 / 100 |

Login LCP was 2.46 s on mobile and 0.54 s on desktop. The final trace measured CLS 0 on the sampled transitions. Before the fix, Dashboard mobile CLS was 0.140, Analytics mobile CLS was 0.094 and Analytics desktop CLS was 0.163. Mobile transition TBT measured 6.8 ms for Dashboard, 0 ms for Sessions and 43.2 ms for Analytics. Cold-load performance on protected routes and production field performance remain NOT VERIFIED. Raw local evidence includes `artifacts/frontend-qa/lighthouse-summary-before-fix.json`, `lighthouse-summary.json` and the two User Flow reports.

## Reproduction

With the isolated PostgreSQL environment from [testing.md](testing.md), run these commands from the repository root.

```powershell
dotnet test 'FOCUS ASSISTANT.slnx' -c Release --no-build -v minimal
cd Focus.Web
npm ci
npm run typecheck
npm run lint
npm run format:check
npm run api:check
npm test
npm run build
npm audit --audit-level=moderate
$env:FOCUS_CAPTURE_QA = '1'
$env:FOCUS_CAPTURE_DESIGN = '1'
npm run test:e2e
npm run test:e2e:qa
npm run test:e2e:zoom
npm run design:pdf
```

Run actionlint from the repository root. Browser reports are in `Focus.Web/test-results/`. Start the owner walkthrough with the [manual review checklist](manual-review-checklist.md).
