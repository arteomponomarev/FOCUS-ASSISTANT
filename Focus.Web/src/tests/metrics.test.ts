import { expect, it } from 'vitest'
import { estimateDistribution } from '../features/analytics/data'
import { change, progressHeadline } from '../features/analytics/Progress'
import { calendarRange, duration, rating } from '../ui/format'

it('keeps seven estimated states and calculates duration ratios', () => {
  const values = estimateDistribution({ Focused: 30, Idle: 50, Reading: 20 })
  expect(values).toHaveLength(7)
  expect(values.find((value) => value.state === 'Reading')?.percent).toBe(20)
  expect(values.find((value) => value.state === 'Focused')).toEqual({
    state: 'Focused',
    seconds: 30,
    percent: 30,
  })
  expect(estimateDistribution({}).every((value) => value.percent === 0)).toBe(true)
})

it('distinguishes rating points, percentage points and unavailable comparisons', () => {
  const metric = {
    name: 'Productivity',
    current: 4,
    previous: 3,
    historicalMean: null,
    historicalCount: 0,
    difference: 1,
    eligible: true,
    relativePercent: null,
    unit: 'points',
  }
  expect(change(metric)).toBe('+1 pts')
  expect(change({ ...metric, unit: 'percent', difference: -14 })).toBe('-14 pp')
  expect(change({ ...metric, unit: 'per minute', relativePercent: 33.3 })).toBe('+1 (+33.3%)')
  expect(change({ ...metric, eligible: false })).toBe('—')
})

it('renders missing ratings without inventing data and rejects reversed dates', () => {
  expect(rating(null)).toBe('—')
  expect(duration(3700)).toBe('1h 1m')
  expect(calendarRange('2026-11-25', '2026-11-22')).toBeNull()
  expect(calendarRange('2026-11-25', '2026-11-25')?.From).toBeTruthy()
})

it('describes recent self-ratings only when a comparison is available', () => {
  const score = {
    name: 'Productivity',
    unit: 'points',
    current: 4,
    previous: 3,
    historicalMean: null,
    historicalCount: 0,
    eligible: true,
    difference: 1,
    relativePercent: null,
  }
  expect(progressHeadline([score])).toContain('higher')
  expect(progressHeadline([{ ...score, difference: -1 }])).toContain('lower')
  expect(progressHeadline([{ ...score, difference: 0 }])).toContain('steady')
  expect(progressHeadline([{ ...score, eligible: false }])).toContain('More rated')
  expect(
    progressHeadline([score, { ...score, name: 'Distracting apps', difference: 10 }]),
  ).toContain('mixed')
})
