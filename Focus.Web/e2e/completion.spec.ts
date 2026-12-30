import { expect, test } from '@playwright/test'
import { nav, registerByApi, signIn } from './support'

test('completion survives a failed refresh and keeps existing goal outcomes', async ({
  page,
  request,
}) => {
  const account = await registerByApi(request, 'Completion regression')
  await page.goto('/login')
  await signIn(page, account)
  await page.getByRole('link', { name: 'New session' }).click()
  for (const [i, name] of ['Finished', 'Partial', 'Pending task'].entries()) {
    await page.getByRole('button', { name: 'Add goal', exact: true }).click()
    await page.getByLabel('Goal ' + (i + 1), { exact: true }).fill(name)
  }
  await page.getByRole('button', { name: 'Create session' }).click()
  await page.getByRole('button', { name: 'Start session' }).click()
  const finish = page.getByRole('button', { name: 'Finish session' })
  await finish.waitFor()
  for (const [name, status] of [
    ['Finished', 'Completed'],
    ['Partial', 'PartiallyCompleted'],
  ] as const) {
    const saved = page.waitForResponse(
      (r) => r.url().includes('/goals/') && r.request().method() === 'PATCH',
    )
    await page.getByLabel('Outcome: ' + name).selectOption(status)
    expect((await saved).ok()).toBe(true)
    await expect(page.getByLabel('Outcome: ' + name)).toHaveValue(status)
  }
  await finish.click()
  const dialog = page.getByRole('dialog')
  for (const name of ['Finished', 'Partial', 'Pending task']) {
    const field = dialog.getByLabel('Outcome for ' + name)
    await expect(field.locator('option').first()).toHaveText(
      name === 'Pending task' ? 'Leave pending' : 'Keep current outcome',
    )
    await field.selectOption('')
  }
  await dialog.getByLabel('Concentration').selectOption('4')
  await dialog.getByLabel('Productivity').selectOption('3')
  const path = '/api/v1' + new URL(page.url()).pathname
  let posts = 0
  let failedReads = 0
  await page.route('**' + path, async (route) => {
    if (posts && route.request().method() === 'GET') {
      failedReads++
      await route.fulfill({ status: 503, json: { title: 'Temporary failure', status: 503 } })
    } else await route.continue()
  })
  await page.route('**' + path + '/complete', async (route) => {
    posts++
    expect(route.request().postDataJSON().goalOutcomes).toEqual([])
    await route.continue()
  })
  await dialog.getByRole('button', { name: 'Save completion' }).click()
  await expect.poll(() => failedReads).toBeGreaterThan(0)
  await expect(page.getByRole('heading', { name: 'Completed session' })).toBeVisible()
  await expect(finish).toHaveCount(0)
  await expect(page.locator('.session-result')).toContainText('4 / 5')
  await expect(page.locator('.session-result')).toContainText('3 / 5')
  await expect(page.locator('.goal-list')).toContainText('Completed')
  await expect(page.locator('.goal-list')).toContainText('Partially completed')
  await expect(page.locator('.goal-list')).toContainText('Pending')
  expect(posts).toBe(1)
  await page.unroute('**' + path)
  await page.getByRole('button', { name: 'Try again' }).first().click()
  await expect(page.getByRole('heading', { name: 'Completed session' })).toBeVisible()
  await expect(finish).toHaveCount(0)
  expect(posts).toBe(1)
})

test('failed completion stays editable and errors remain visible', async ({ page, request }) => {
  const account = await registerByApi(request, 'Failed completion')
  await page.goto('/login')
  await signIn(page, account)
  await page.getByRole('link', { name: 'New session' }).click()
  await page.getByRole('button', { name: 'Create session' }).click()
  await page.getByRole('button', { name: 'Start session' }).click()
  const finish = page.getByRole('button', { name: 'Finish session' })
  await finish.click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Concentration').selectOption('4')
  await dialog.getByLabel('Productivity').selectOption('3')
  const path = '/api/v1' + new URL(page.url()).pathname
  let posts = 0
  await page.route('**' + path + '/complete', async (route) => {
    posts++
    const status = posts === 1 ? 500 : 403
    await route.fulfill({ status, json: { status } })
  })
  const save = dialog.getByRole('button', { name: 'Save completion' })
  await save.click()
  await expect(dialog).toContainText('The server is having trouble. Try again shortly.')
  await expect(dialog.getByLabel('Productivity')).toHaveValue('3')
  await save.click()
  await expect(dialog).toContainText('This action is not available to your account.')
  await expect(dialog.getByRole('button', { name: 'Back to session' })).toBeEnabled()
  await dialog.getByRole('button', { name: 'Back to session' }).click()
  await expect(finish).toBeEnabled()
  await expect(page.getByRole('heading', { name: 'Completed session' })).toHaveCount(0)
  expect(posts).toBe(2)
  await page.route('**' + path, (route) => route.fulfill({ status: 404, json: { status: 404 } }))
  await page.reload()
  await signIn(page, account)
  await expect(page.getByText('This item is no longer available.')).toBeVisible()
})

test('daily charts retain visible bars across themes, ranges and screen widths', async ({
  page,
  request,
}, info) => {
  test.setTimeout(90000)
  const account = await registerByApi(request, 'Chart regression')
  await page.goto('/login')
  const login = await signIn(page, account)
  const headers = { Authorization: 'Bearer ' + (await login.json()).accessToken }
  const created = await request.post('/api/v1/sessions', {
    headers,
    data: { plannedDurationSeconds: 900 },
  })
  const path = '/api/v1/sessions/' + (await created.json()).id
  const started = await request.post(path + '/start', { headers })
  expect(started.ok()).toBe(true)
  const { startedAt } = await started.json()
  expect(startedAt).toBeTruthy()
  expect(
    (
      await request.post(path + '/complete', {
        headers,
        data: { selfReportedProductivity: 3, selfReportedConcentration: 4, goalOutcomes: [] },
      })
    ).ok(),
  ).toBe(true)
  const results = []
  for (const theme of ['Light', 'Dark', 'Ocean', 'Forest', 'Sand']) {
    await page.setViewportSize({ width: 1440, height: 900 })
    if (theme !== 'Light') {
      await nav(page, 'Settings').click()
      await page.getByRole('link', { name: 'Appearance' }).click()
      await page.getByRole('radio', { name: theme }).check()
      const saved = page.waitForResponse(
        (r) => r.url().endsWith('/appearance') && r.request().method() === 'PUT',
      )
      await page.getByRole('button', { name: 'Save theme' }).click()
      expect((await saved).ok()).toBe(true)
    }
    await nav(page, 'Analytics').click()
    const chart = page.getByRole('region', { name: 'Productivity trend' }).locator('.chart-plot')
    await chart.waitFor()
    for (const days of [7, 30, 90]) {
      // Anchor every range to the recorded session, in the browser's calendar.
      const dates = await page.evaluate(
        ({ startedAt, days }) => {
          const date = new Date(startedAt)
          const format = (day: Date) =>
            [day.getFullYear(), day.getMonth() + 1, day.getDate()]
              .map((x) => String(x).padStart(2, '0'))
              .join('-')
          const through = format(date)
          date.setDate(date.getDate() - days + 1)
          return { through, from: format(date) }
        },
        { startedAt, days },
      )
      await page.getByLabel('Through date').fill(dates.through)
      await page.getByLabel('From date').fill(dates.from)
      await expect(page.getByLabel('From date')).toHaveValue(dates.from)
      await expect(chart.locator('.chart-column')).toHaveCount(days)
      for (const width of [375, 768, 1440]) {
        await page.setViewportSize({ width, height: 900 })
        const stats = await chart.evaluate((e) => {
          const scroller = e.parentElement!
          const bar = e.querySelector('.chart-bar')!
          const labels = scroller.nextElementSibling!
          const scroll = scroller.scrollWidth - scroller.clientWidth
          scroller.scrollLeft = scroll
          return {
            bar: bar.getBoundingClientRect().width,
            scroll,
            offset: scroller.scrollLeft,
            overflow: document.documentElement.scrollWidth - innerWidth,
            labels: labels.scrollWidth <= labels.clientWidth,
            tooltip: !!bar.getAttribute('title'),
            color: getComputedStyle(document.documentElement).color,
          }
        })
        expect(stats.bar).toBeGreaterThanOrEqual(10)
        expect(stats.overflow).toBe(0)
        expect(stats.labels).toBe(true)
        expect(stats.tooltip).toBe(true)
        if (days === 90) expect(stats.offset).toBeGreaterThan(0)
        results.push({ theme, days, width, ...stats })
        if (theme === 'Light' || days === 90) {
          const figure = chart.locator('../..')
          await figure.evaluate((e) => e.scrollIntoView({ block: 'center' }))
          await figure.screenshot({
            path: info.outputPath(theme + '-' + days + '-' + width + '.png'),
          })
        }
      }
    }
  }
  await info.attach('chart-measurements', {
    body: JSON.stringify(results, null, 2),
    contentType: 'application/json',
  })
  console.log('Chart measurements', JSON.stringify(results))
})
