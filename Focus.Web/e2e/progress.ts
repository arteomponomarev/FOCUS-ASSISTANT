import { expect, type APIRequestContext, type Page } from '@playwright/test'
import { nav } from './support'

export async function checkProgress(page: Page, request: APIRequestContext, accessToken: string) {
  const headers = { Authorization: 'Bearer ' + accessToken }
  const profile = await request.post('/api/v1/settings/work-profiles', {
    headers,
    data: { name: 'Reading', focusMinutes: 25, breakMinutes: 5, rules: [] },
  })
  expect(profile.status()).toBe(201)
  const { id: workProfileId } = await profile.json()
  async function complete(goal: string, score: number, profileId?: string) {
    const created = await request.post('/api/v1/sessions', {
      headers,
      data: { plannedDurationSeconds: 900, workProfileId: profileId, goals: [goal] },
    })
    expect(created.status()).toBe(201)
    const session = await created.json()
    const path = '/api/v1/sessions/' + session.id
    expect((await request.post(path + '/start', { headers })).ok()).toBe(true)
    expect(
      (
        await request.post(path + '/complete', {
          headers,
          data: {
            selfReportedProductivity: score,
            selfReportedConcentration: 4,
            goalOutcomes: [{ goalId: session.goals[0].id, status: 'Completed' }],
          },
        })
      ).ok(),
    ).toBe(true)
    return session.id
  }
  await complete('Read a chapter', 4, workProfileId)
  await nav(page, 'Analytics').click()
  await page.getByRole('button', { name: '30 days' }).click()
  await expect(page.getByText(/Last 30 days · 2 completed/)).toBeVisible()
  await page.getByLabel('Trend metric').selectOption('Concentration')
  await expect(page.getByText('View data: Concentration')).toBeVisible()
  await page.getByText('Compare two sessions', { exact: true }).click()
  await page.getByRole('button', { name: /Read a chapter/ }).click()
  await page.getByRole('button', { name: /Review the research notes/ }).click()
  await expect(page.getByText(/Different profiles/)).toBeVisible()
  await expect(page.getByRole('cell', { name: '+1 pts', exact: true })).toBeVisible()
  await expect(page.getByRole('row', { name: /Productivity 4 \/ 5 3 \/ 5 \+1 pts/ })).toBeVisible()
  await page.setViewportSize({ width: 320, height: 740 })
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(321)
  await page.getByLabel('Work profile', { exact: true }).selectOption(workProfileId)
  await page.getByText('Latest session and personal averages', { exact: true }).click()
  await expect(page.getByText('You completed all your goals.')).toBeVisible()
  await expect(page.getByText(/Cold Start · 0 earlier sessions/)).toBeVisible()
  await expect(page.getByText(/Different profiles/)).toHaveCount(0)
}
