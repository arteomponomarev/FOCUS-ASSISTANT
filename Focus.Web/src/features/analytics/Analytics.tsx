import { useId, useMemo, useState } from 'react'
import type { Model } from '../../api/client'
import { Distribution, Trend } from '../../ui/charts'
import { Failure, Skeleton } from '../../ui/feedback'
import { calendarRange, dayLabel, duration, recentRange } from '../../ui/format'
import { Button, Field, PageTitle, Section } from '../../ui/primitives'
import { useWorkProfilePickerInfiniteQuery } from '../settings/data'
import { ProgressDashboard } from './Progress'
import { timeZone, useStatisticsQuery, useSummaryQuery } from './data'
import { SessionResearch } from './SessionResearch'

const measures = ['Productivity', 'Concentration', 'Goal completion', 'Distracting apps'] as const
const periods = ['Day', 'Week', 'Month'] as const satisfies Model['ReportPeriod'][]

export default function Analytics() {
  const initial = useMemo(() => recentRange(30), [])
  const [from, setFrom] = useState(initial.from)
  const [through, setThrough] = useState(initial.through)
  const [period, setPeriod] = useState<Model['ReportPeriod']>('Day')
  const filterId = useId()
  const [measure, setMeasure] = useState<(typeof measures)[number]>('Productivity')
  const [profile, setProfile] = useState('')
  const profiles = useWorkProfilePickerInfiniteQuery()
  const range = calendarRange(from, through)
  const valid =
    !!range?.From &&
    !!range?.To &&
    (Date.parse(range.To) - Date.parse(range.From)) / 86_400_000 <= 366
  const params = { ...range, TimeZone: timeZone, ProfileId: profile || undefined }
  const [details, setDetails] = useState(false)
  const summary = useSummaryQuery(params, { skip: !valid || !details })
  const chart = useStatisticsQuery({ ...params, Period: period }, { skip: !valid })
  const buckets = chart.currentData?.buckets ?? []
  const points = (select: (value: Model['ReportMetrics']) => number | null) =>
    buckets.map((bucket) => ({ label: dayLabel(bucket.from), value: select(bucket.metrics) }))
  const total = summary.currentData?.metrics
  const observed = total?.distractingActivityPercentage != null

  return (
    <>
      <PageTitle title="Analytics">
        Review activity signals, estimated states, and your own ratings.
      </PageTitle>
      <div className="stack roomy">
        <div className="card">
          <div className="form-grid">
            <div className="field">
              <label htmlFor="analytics-profile">Work profile</label>
              <select
                id="analytics-profile"
                value={profile}
                onChange={(event) => setProfile(event.target.value)}
              >
                <option value="">All profiles</option>
                {profiles.currentData?.pages
                  .flatMap((page) => page.items)
                  .map((item) => (
                    <option key={item.id} value={item.id}>
                      {item.name}
                    </option>
                  ))}
              </select>
              {profiles.hasNextPage && (
                <Button
                  kind="secondary"
                  busy={profiles.isFetchingNextPage}
                  onClick={() => void profiles.fetchNextPage()}
                >
                  Load more profiles
                </Button>
              )}
              {profiles.isError && (
                <Failure error={profiles.error} retry={() => void profiles.refetch()} />
              )}
            </div>
            <div className="field">
              <label htmlFor="trend-measure">Trend metric</label>
              <select
                id="trend-measure"
                value={measure}
                onChange={(e) =>
                  setMeasure(measures.find((item) => item === e.target.value) ?? 'Productivity')
                }
              >
                {measures.map((item) => (
                  <option key={item}>{item}</option>
                ))}
              </select>
            </div>
          </div>
        </div>
        <ProgressDashboard key={profile} profileId={params.ProfileId}>
          <Section title="Productivity trends" subtitle={'Selected dates · ' + timeZone}>
            <div className="form-grid">
              <Field
                label="From date"
                type="date"
                value={from}
                onChange={(event) => setFrom(event.target.value)}
              />
              <Field
                label="Through date"
                type="date"
                value={through}
                onChange={(event) => setThrough(event.target.value)}
              />
              <div className="field">
                <label htmlFor={filterId}>Group by</label>
                <select
                  id={filterId}
                  value={period}
                  onChange={(event) =>
                    setPeriod(periods.find((item) => item === event.target.value) ?? 'Day')
                  }
                >
                  {periods.map((item) => (
                    <option key={item}>{item}</option>
                  ))}
                </select>
              </div>
            </div>
            {!valid && (
              <p className="field-error" role="alert">
                Choose a valid date range of up to 366 days.
              </p>
            )}
            {valid &&
              (!chart.currentData && !chart.isError ? (
                <Skeleton label="Loading report…" />
              ) : chart.isError ? (
                <Failure error={chart.error} retry={() => void chart.refetch()} />
              ) : (
                <Trend
                  label={measure}
                  unit={
                    measure === 'Productivity' || measure === 'Concentration'
                      ? 'Rating out of 5'
                      : 'Percent'
                  }
                  maximum={measure === 'Productivity' || measure === 'Concentration' ? 5 : 100}
                  points={points((m) => {
                    if (measure === 'Productivity') return m.averageSelfReportedProductivity
                    if (measure === 'Concentration') return m.averageSelfReportedConcentration
                    if (measure === 'Goal completion')
                      return m.goals.total ? m.goals.completionPercentage : null
                    return m.distractingActivityPercentage ?? null
                  })}
                />
              ))}
          </Section>
        </ProgressDashboard>
        {valid && (
          <details className="card" onToggle={(e) => setDetails(e.currentTarget.open)}>
            <summary className="chart-summary">Detailed statistics</summary>
            <div className="stack">
              <p className="research-note">
                Computer activity provides behavioral signals. Estimated states are heuristic.
                Ratings are self-reported.
              </p>
              {details && (
                <Section title="Period totals">
                  {summary.isError ? (
                    <Failure error={summary.error} retry={() => void summary.refetch()} />
                  ) : !total ? (
                    <Skeleton label="Loading totals…" />
                  ) : (
                    <div className="panel-grid evenly">
                      <dl className="kv">
                        <div>
                          <dt>Active time</dt>
                          <dd>{duration(total.trackedActiveSeconds)}</dd>
                        </div>
                        <div>
                          <dt>Keyboard events</dt>
                          <dd>{observed ? total.keyboardEvents : '—'}</dd>
                        </div>
                        <div>
                          <dt>Mouse clicks</dt>
                          <dd>{observed ? total.mouseClicks : '—'}</dd>
                        </div>
                        <div>
                          <dt>Window switches</dt>
                          <dd>{observed ? total.windowSwitches : '—'}</dd>
                        </div>
                        <div>
                          <dt>Idle time</dt>
                          <dd>{observed ? duration(total.observedIdleSeconds) : '—'}</dd>
                        </div>
                      </dl>
                      <Distribution seconds={total.estimatedStateSeconds} />
                    </div>
                  )}
                </Section>
              )}

              <SessionResearch
                key={range.From + ':' + range.To + ':' + profile}
                range={{ ...range, ProfileId: params.ProfileId }}
              />
            </div>
          </details>
        )}
      </div>
    </>
  )
}
