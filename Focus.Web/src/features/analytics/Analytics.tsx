import { useId, useMemo, useState } from 'react'
import type { Model } from '../../api/client'
import { Distribution, Trend } from '../../ui/charts'
import { Empty, Failure, Skeleton } from '../../ui/feedback'
import { calendarRange, dayLabel, duration, recentRange } from '../../ui/format'
import { Button, Field, PageTitle, Section } from '../../ui/primitives'
import { useWorkProfilePickerInfiniteQuery } from '../settings/data'
import { ProgressDashboard } from './Progress'
import { timeZone, useStatisticsQuery, useSummaryQuery } from './data'
import { SessionResearch } from './SessionResearch'

const periods = ['Day', 'Week', 'Month'] as const satisfies Model['ReportPeriod'][]

export default function Analytics() {
  const initial = useMemo(() => recentRange(30), [])
  const [from, setFrom] = useState(initial.from)
  const [through, setThrough] = useState(initial.through)
  const [period, setPeriod] = useState<Model['ReportPeriod']>('Day')
  const filterId = useId()
  const [profile, setProfile] = useState('')
  const profiles = useWorkProfilePickerInfiniteQuery()
  const range = calendarRange(from, through)
  const valid =
    !!range?.From &&
    !!range?.To &&
    (Date.parse(range.To) - Date.parse(range.From)) / 86_400_000 <= 366
  const params = { ...range, TimeZone: timeZone, ProfileId: profile || undefined }
  const summary = useSummaryQuery(params, { skip: !valid })
  const chart = useStatisticsQuery({ ...params, Period: period }, { skip: !valid })
  const buckets = chart.currentData?.buckets ?? []
  const points = (select: (value: Model['ReportMetrics']) => number | null) =>
    buckets.map((bucket) => ({ label: dayLabel(bucket.from), value: select(bucket.metrics) }))
  const total = summary.currentData?.metrics

  return (
    <>
      <PageTitle title="Analytics">
        Review activity signals, estimated states, and your own ratings.
      </PageTitle>
      <div className="stack roomy">
        <Section title="Report period" subtitle={'Calendar time zone: ' + timeZone}>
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
        </Section>
        <p className="research-note">
          Computer activity provides behavioral signals. Estimated states are heuristic.
          Concentration and productivity ratings are self-reported.
        </p>
        {valid &&
          ((!chart.currentData && !chart.isError) || (!total && !summary.isError) ? (
            <div className="card">
              <Skeleton label="Loading report…" />
            </div>
          ) : (
            <>
              {chart.isError && <Failure error={chart.error} retry={() => void chart.refetch()} />}
              {chart.currentData &&
                total?.sessions === 0 &&
                total.trackedActiveSeconds === 0 &&
                !Object.values(total.estimatedStateSeconds).some((value) => value > 0) && (
                  <div className="card">
                    <Empty title="No sessions in this period">
                      Select another period or add a session.
                    </Empty>
                  </div>
                )}
              {chart.currentData && (
                <div className="panel-grid evenly">
                  <Section title="Distracting apps" subtitle="Share of observed desktop time">
                    <Trend
                      label="Distracting apps"
                      unit="Percent"
                      maximum={100}
                      points={points((m) => m.distractingActivityPercentage ?? null)}
                    />
                  </Section>
                  <Section title="Estimated focused time" subtitle="Duration classified as Focused">
                    <Trend
                      label="Estimated focused time"
                      unit="Minutes"
                      points={points((m) =>
                        Object.values(m.estimatedStateSeconds).some((value) => value > 0)
                          ? (m.estimatedStateSeconds.Focused ?? 0) / 60
                          : null,
                      )}
                    />
                  </Section>
                  <Section title="Goal completion" subtitle="Based on recorded outcomes">
                    <Trend
                      label="Goal completion"
                      unit="Percent"
                      maximum={100}
                      alt
                      points={points((m) => (m.goals.total ? m.goals.completionPercentage : null))}
                    />
                  </Section>
                  <Section title="Self-reported concentration">
                    <Trend
                      label="Concentration"
                      unit="Rating out of 5"
                      maximum={5}
                      points={points((m) => m.averageSelfReportedConcentration)}
                    />
                  </Section>
                  <Section title="Self-reported productivity">
                    <Trend
                      label="Productivity"
                      unit="Rating out of 5"
                      maximum={5}
                      alt
                      points={points((m) => m.averageSelfReportedProductivity)}
                    />
                  </Section>
                  <Section title="Window switches">
                    <Trend
                      label="Window switches"
                      unit="Switches"
                      points={points((m) =>
                        m.distractingActivityPercentage == null ? null : m.windowSwitches,
                      )}
                    />
                  </Section>
                  <Section title="Observed idle time">
                    <Trend
                      label="Observed idle time"
                      unit="Minutes"
                      alt
                      points={points((m) =>
                        m.distractingActivityPercentage == null ? null : m.observedIdleSeconds / 60,
                      )}
                    />
                  </Section>
                </div>
              )}
              <Section title="Period totals">
                {summary.isError ? (
                  <Failure error={summary.error} retry={() => void summary.refetch()} />
                ) : (
                  total && (
                    <div className="panel-grid evenly">
                      <dl className="kv">
                        <div>
                          <dt>Active time</dt>
                          <dd>{duration(total.trackedActiveSeconds)}</dd>
                        </div>
                        <div>
                          <dt>Keyboard events</dt>
                          <dd>{total.keyboardEvents}</dd>
                        </div>
                        <div>
                          <dt>Mouse clicks</dt>
                          <dd>{total.mouseClicks}</dd>
                        </div>
                        <div>
                          <dt>Window switches</dt>
                          <dd>{total.windowSwitches}</dd>
                        </div>
                        <div>
                          <dt>Idle time</dt>
                          <dd>{duration(total.observedIdleSeconds)}</dd>
                        </div>
                      </dl>
                      <Distribution seconds={total.estimatedStateSeconds} />
                    </div>
                  )
                )}
              </Section>
              <ProgressDashboard key={profile} profileId={params.ProfileId} />
              <SessionResearch
                key={range.From + ':' + range.To + ':' + profile}
                range={{ ...range, ProfileId: params.ProfileId }}
              />
            </>
          ))}
      </div>
    </>
  )
}
