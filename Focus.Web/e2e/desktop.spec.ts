import { expect, test } from '@playwright/test'
import { releasesApi } from '../src/features/desktop/release'

test.use({ locale: 'ru-RU' })

test('shows a verified Windows ZIP and handles unavailable releases at mobile width', async ({
  page,
}) => {
  await page.setViewportSize({ width: 320, height: 750 })
  await page.route(releasesApi, (route) =>
    route.fulfill({
      json: {
        tag_name: 'desktop-v0.3.0',
        draft: false,
        prerelease: false,
        published_at: '2026-12-20T20:00:00Z',
        assets: [
          { name: 'FocusAssistant-0.3.0-win-x64.zip', size: 1024 * 1024, state: 'uploaded' },
          { name: 'FocusAssistant-0.3.0-win-x64.zip.sha256', size: 99, state: 'uploaded' },
        ],
      },
    }),
  )
  await page.goto('/login')
  await page.getByRole('link', { name: 'Download for Windows' }).click()
  await expect(page.getByRole('heading', { name: 'Focus Assistant for Windows' })).toBeVisible()
  await expect(page.getByRole('link', { name: 'Download for Windows' })).toHaveAttribute(
    'href',
    /desktop-v0.3.0\/FocusAssistant-0.3.0-win-x64.zip/,
  )
  await expect(page.getByText('Version 0.3.0', { exact: false })).toContainText('Dec 20, 2026')
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(320)
  await page.unroute(releasesApi)
  await page.route(releasesApi, (route) =>
    route.fulfill({
      json: {
        tag_name: 'desktop-v0.4.0',
        draft: false,
        prerelease: false,
        published_at: '2026-12-27T18:00:00Z',
        assets: [
          'FocusAssistantSetup.exe',
          'FocusAssistantSetup.exe.sha256',
          'FocusAssistant-0.4.0-win-x64.zip',
          'FocusAssistant-0.4.0-win-x64.zip.sha256',
        ].map((name) => ({ name, state: 'uploaded', size: 1024 })),
      },
    }),
  )
  await page.reload()
  await expect(page.getByRole('link', { name: 'Download for Windows' })).toHaveAttribute(
    'href',
    /desktop-v0.4.0\/FocusAssistantSetup.exe$/,
  )
  await expect(page.getByRole('link', { name: 'Portable ZIP' })).toBeVisible()
  await page.unroute(releasesApi)
  await page.route(releasesApi, (route) => route.fulfill({ status: 404 }))
  await page.reload()
  await expect(page.getByRole('status')).toContainText('Windows build is unavailable')
})
