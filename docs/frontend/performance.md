# Frontend performance

Primary routes are lazy-loaded, and Vite fingerprints generated assets. The API paginates potentially long lists. TanStack Query caches current-user data and invalidates relevant keys after writes. CSS charts use the loaded API buckets. The app uses system fonts and embedded styling for its visual accents.

## Local measurements

Lighthouse 12.8.2 used its default mobile profile in headless Google Chrome on Windows against the local production preview of `/login`.

| Measurement | Result |
| --- | ---: |
| Performance | 96/100 |
| Accessibility | 100/100 |
| Largest Contentful Paint | 2.5 s |
| Total Blocking Time | 0 ms |
| Cumulative Layout Shift | 0 |

The release candidate build emitted an entry JavaScript chunk of 373.75 kB (119.71 kB gzip) and CSS of 16.83 kB (4.71 kB gzip). Route and supporting chunks are loaded separately. Build output includes two Rollup annotation warnings from the Zod dependency. See the [independent QA report](final-qa-report.md#performance) for the mobile and desktop recheck, authenticated Lighthouse User Flows and measured layout shifts.

To reproduce, launch `npm run preview -- --port 4176` after building, set `CHROME_PATH` if Chrome discovery requires it, then run the command below. Use a local artifacts directory for the JSON report.

```powershell
npx --yes lighthouse@12.8.2 http://127.0.0.1:4176/login --only-categories=performance,accessibility --chrome-flags="--headless --disable-gpu" --output=json --output-path=../artifacts/frontend-lighthouse.json
```
