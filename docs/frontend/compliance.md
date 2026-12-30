# Frontend and Adaptive UI diploma evidence

Verification used the Release ASP.NET Core build, an isolated PostgreSQL 17 cluster and locally served Vite production assets on November 22, 2026. PASS applies to the named implementation and sampled evidence.

## Mandatory Front-end Development

| Requirement | Status | Evidence |
| --- | --- | --- |
| React SPA, TypeScript and bundler | PASS | `Focus.Web/package.json`, `tsconfig.json`, `vite.config.ts`; typecheck and production build |
| At least four functional routes | PASS | `Focus.Web/src/app/App.tsx`; authenticated browser workflows cover overview, history, creation, details, analytics and settings |
| Feature modules, shared components, styles and hooks | PASS | `Focus.Web/src/features`, `src/ui`, `src/styles`, `src/app` |
| Local and global state | PASS | [State management](state-management.md); TanStack Query, theme context and in-memory authentication |
| Central HTTP client and typed real API | PASS | `Focus.Web/src/api`; generated TypeScript check, `ContractTests.GeneratedOpenApiMatchesTheVersionedContract`, PostgreSQL-backed browser tests |
| Forms and validation | PASS | Authentication, creation, completion and settings; `forms.test.tsx`, `workflows.spec.ts`, `settings.spec.ts` |
| Lists, filtering and sorting | PASS | `Focus.Web/src/features/sessions/History.tsx`, `SessionList.tsx`; status and sort Playwright test |
| Loading, empty and recoverable error states | PASS | `Focus.Web/src/ui/feedback.tsx`; feature-level conditional rendering and retry actions |
| Normalized 401, 403, 404 and 500 handling | PASS | `Focus.Web/src/api/errors.ts`, `transport.ts`; runtime unauthorized route and unit-tested response normalization |
| ESLint and Prettier | PASS | `Focus.Web/eslint.config.js`, `.prettierrc.json`; local checks |
| At least three unit-tested components/services | PASS | `Focus.Web/src/tests`; form and session controls, analytics transformation and HTTP transport |
| At least two browser integration flows | PASS | `Focus.Web/e2e/workflows.spec.ts` and `settings.spec.ts`; real ASP.NET Core and PostgreSQL |
| Reproducible startup and architecture guide | PASS | [README](../../README.md), [Architecture](architecture.md), [Testing](testing.md) |
| Backend regression suite | PASS | 29 backend tests and nine API integration tests passed; application code and migrations preserved |

## Mandatory Adaptive UI

| Requirement | Status | Evidence |
| --- | --- | --- |
| Mobile, tablet and desktop layouts | PASS | [Responsive audit](../design/responsive-audit.md); 320–1920 CSS px |
| Responsive grid, relative units and scalable text/icons | PASS | `Focus.Web/src/styles`; CSS Grid, Flexbox, fluid spacing and Lucide |
| Portrait and landscape | PASS | Browser checks at phone and tablet orientations |
| Native browser zoom | PASS | `Focus.Web/e2e/zoom.spec.ts`; settings-driven 125%, 150% and 200% reflow on the four main routes |
| Accessible navigation | PASS | `Focus.Web/src/app/layout.tsx`; labeled landmarks, skip link, visible keyboard focus and touch navigation |
| Minimum 44px touch targets | PASS | Browser measured visible primary controls and links on seven sampled screens at 390 CSS px; exhaustive settings and modal variants outside the sample |
| WCAG 2.1 AA text and focus contrast | PARTIAL | axe findings and measured token ratios are recorded in the responsive audit; full WCAG conformance not assessed |
| Consistent reusable components and states | PASS | `Focus.Web/src/ui`; [design tokens and states](../design/design-system.md) |
| Three-device design artifact | PASS | [Adaptive UI PDF](../design/focus-assistant-adaptive-ui.pdf); five screens per device and a design-system plate |
| Real mobile keyboards and assistive technology | NOT VERIFIED | Physical-device and screen-reader walkthrough pending |

## Advanced

| Requirement | Status | Evidence |
| --- | --- | --- |
| Feature-based architecture and route code splitting | PASS | Vite production chunks and route-level React lazy imports |
| Efficient server state | PASS | Query keys, cancellation, invalidation, paginated sessions/signals/profiles |
| Data visualization | PASS | CSS trends, distribution, accessible numeric tables and real API research metrics |
| Dark and light themes | PASS | Local preference, live switching and axe on both mobile overview themes |
| Automated accessibility and keyboard checks | PASS | `Focus.Web/e2e/responsive.spec.ts`; sampled axe, outline, keyboard modal and focus restoration |
| Performance measurement | PASS | [Lighthouse report and scope](performance.md); local /login measurement |
| Frontend CI configuration | PASS | `.github/workflows/frontend-ci.yml` syntax checked with actionlint |
| Hosted CI and external production deployment | NOT VERIFIED | Local verification without remote release execution |
