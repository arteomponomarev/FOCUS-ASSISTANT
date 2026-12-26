import { useEffect, useId, useState } from 'react'
import { Link } from 'react-router-dom'
import type { Model } from '../../api/client'
import { Failure, Skeleton } from '../../ui/feedback'
import { dayLabel, duration, rating, timestamp } from '../../ui/format'
import { Button, Pagination, Section } from '../../ui/primitives'
import { sessionTitle, useSessionListQuery, type Session } from '../sessions/data'
import { useProgressQuery } from './data'

type Report = Model['ProgressReport']
type Metric = Model['MetricComparison']
const number = new Intl.NumberFormat('en', { maximumFractionDigits: 2 })
const signed = new Intl.NumberFormat('en', { maximumFractionDigits: 2, signDisplay: 'exceptZero' })

function format(value: number | null, unit: string) {
  if (value == null) return '—'
  return number.format(value) + (unit === 'percent' ? '%' : unit === 'points' ? ' / 5' : '')
}

export function change(metric: Metric) {
  if (!metric.eligible || metric.difference == null) return '—'
  const suffix = metric.unit === 'percent' ? ' pp' : metric.unit === 'points' ? ' pts' : ''
  const relative =
    metric.relativePercent == null ? '' : ' (' + signed.format(metric.relativePercent) + '%)'
  return signed.format(metric.difference) + suffix + relative
}

function Comparison({ metrics, baseline = false }: { metrics: Metric[]; baseline?: boolean }) {
  return (
    <div className="progress-table" tabIndex={0} role="region" aria-label="Comparison values">
      <table className="session-table">
        <thead>
          <tr>
            <th scope="col">Measure</th>
            <th scope="col">Current</th>
            <th scope="col">Previous</th>
            <th scope="col">Change</th>
            {baseline && <th scope="col">Similar sessions</th>}
          </tr>
        </thead>
        <tbody>
          {metrics.map((metric) => (
            <tr key={metric.name}>
              <th scope="row">
                {metric.name}
                {['per minute', 'minutes'].includes(metric.unit) && <small> · {metric.unit}</small>}
              </th>
              <td>{format(metric.current, metric.unit)}</td>
              <td>{format(metric.previous, metric.unit)}</td>
              <td>{change(metric)}</td>
              {baseline && (
                <td>
                  {format(metric.historicalMean, metric.unit)}
                  {metric.historicalCount > 0 && <small> · n={metric.historicalCount}</small>}
                </td>
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

export function Insights({ report }: { report: Report }) {
  if (!report.current) return <p>{report.recommendation}</p>
  const primary = report.metrics.filter((item) =>
    ['Productivity', 'Concentration', 'Goal completion', 'Distracting apps'].includes(item.name),
  )
  return (
    <div className="stack">
      <p className="muted">
        {timestamp(report.current.startedAt)}
        {report.previous && ' · Compared with ' + timestamp(report.previous.startedAt)}
      </p>
      <p>{report.comparisonNote}</p>
      <p className="muted">
        {report.level} · {report.historyCount} earlier sessions. Averages for similar sessions need{' '}
        {report.baselineMinimum} valid results per measure.
      </p>
      {report.insights.length > 0 && (
        <ul>
          {report.insights.map((text) => (
            <li key={text}>{text}</li>
          ))}
        </ul>
      )}
      <p className="notice">{report.recommendation}</p>
      <Comparison metrics={primary} baseline />
      <details>
        <summary className="chart-summary">All session measures</summary>
        <p className="muted">
          Rates use observed minutes. Shares change in percentage points (pp). A dash means missing
          data or insufficient coverage. Low coverage can leave a value visible without a
          comparison. Window switches include changes within one app. Separate app and website
          switches, gaze direction and the purpose of pauses are unavailable.
        </p>
        <Comparison metrics={report.metrics} baseline />
      </details>
    </div>
  )
}

export function SessionInsights({ id, endedAt }: { id: string; endedAt: string | null }) {
  const query = useProgressQuery({ CurrentId: id })
  const { refetch } = query
  useEffect(() => {
    // Let late Agent uploads settle without re-reading the whole history on each signals poll.
    if (!endedAt || Date.now() - Date.parse(endedAt) > 120_000) return
    const timer = window.setTimeout(() => void refetch(), 20_000)
    return () => window.clearTimeout(timer)
  }, [endedAt, refetch])
  return (
    <Section
      title="Session insights"
      action={
        <Button kind="secondary" busy={query.isFetching} onClick={() => void refetch()}>
          Refresh insights
        </Button>
      }
    >
      {query.isError ? (
        <Failure error={query.error} retry={() => void refetch()} />
      ) : query.currentData ? (
        <div className="stack">
          <Insights report={query.currentData} />
          <Baselines report={query.currentData} />
          <Period title="Week of this session vs previous week" period={query.currentData.week} />
          <Period
            title="Month of this session vs previous month"
            period={query.currentData.month}
          />
        </div>
      ) : (
        <Skeleton label="Loading insights…" />
      )}
    </Section>
  )
}

function Baselines({ report }: { report: Report }) {
  const [scope, setScope] = useState<'overall' | 'profile' | 'last7Days' | 'last30Days'>('overall')
  const id = useId()
  return (
    <details>
      <summary className="chart-summary">Personal averages and distributions</summary>
      <p>
        Earlier completed sessions only. Each measure needs {report.baselineMinimum} valid
        observations.
      </p>
      <div className="field">
        <label htmlFor={id}>History</label>
        <select
          id={id}
          value={scope}
          onChange={(event) => {
            const value = event.target.value
            if (
              value === 'profile' ||
              value === 'last7Days' ||
              value === 'last30Days' ||
              value === 'overall'
            )
              setScope(value)
          }}
        >
          <option value="overall">All history in scope</option>
          {report.current?.profileId && <option value="profile">Current session profile</option>}
          <option value="last7Days">Last 7 days</option>
          <option value="last30Days">Last 30 days</option>
        </select>
      </div>
      {report[scope].length === 0 ? (
        <p>No earlier sessions in this period.</p>
      ) : (
        <div className="progress-table" tabIndex={0} role="region" aria-label="Personal averages">
          <table className="session-table">
            <thead>
              <tr>
                {['Measure', 'Samples', 'Mean', 'Median', 'Middle 50%'].map((col) => (
                  <th key={col} scope="col">
                    {col}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {report[scope].map((item) => (
                <tr key={item.name}>
                  <th scope="row">
                    {item.name} · {item.unit}
                  </th>
                  <td>{item.count}</td>
                  <td>{format(item.mean, item.unit)}</td>
                  <td>{format(item.median, item.unit)}</td>
                  <td>
                    {item.lowerQuartile == null
                      ? '—'
                      : format(item.lowerQuartile, item.unit) +
                        ' – ' +
                        format(item.upperQuartile, item.unit)}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </details>
  )
}

function Period({ title, period }: { title: string; period: Model['PeriodComparison'] }) {
  return (
    <details>
      <summary className="chart-summary">
        {title} · {period.count} vs {period.previousCount} sessions
      </summary>
      <p className="muted">
        {dayLabel(period.from)} – {timestamp(period.to)} vs {dayLabel(period.previousFrom)} –{' '}
        {timestamp(period.previousTo)}. Each average needs two valid sessions per period.
      </p>
      <Comparison metrics={period.metrics} />
    </details>
  )
}

function Picker({
  profileId,
  selected,
  pick,
}: {
  profileId?: string
  selected: Session[]
  pick: (row: Session) => void
}) {
  const [page, setPage] = useState(1)
  const query = useSessionListQuery({
    Status: 'Completed',
    ProfileId: profileId,
    Page: page,
    PageSize: 10,
  })
  const list = query.currentData
  if (query.isError) return <Failure error={query.error} retry={() => void query.refetch()} />
  if (!list) return <Skeleton label="Loading completed sessions…" />
  return (
    <div className="stack">
      <p>Choose two completed sessions. The later completion is the current session.</p>
      {list.items.map((row) => {
        const checked = selected.some((item) => item.id === row.id)
        return (
          <Button
            key={row.id}
            aria-pressed={checked}
            kind={checked ? 'primary' : 'secondary'}
            disabled={!checked && selected.length === 2}
            onClick={() => pick(row)}
          >
            {timestamp(row.endedAt)} · {sessionTitle(row)} · {duration(row.activeSeconds)}
          </Button>
        )
      })}
      <Pagination page={page} size={list.pageSize} total={list.totalCount} setPage={setPage} />
    </div>
  )
}

function ManualComparison({ profileId }: { profileId?: string }) {
  const [selected, setSelected] = useState<Session[]>([])
  const [open, setOpen] = useState(false)
  const [current, previous] = selected
  const query = useProgressQuery(
    { CurrentId: current?.id, PreviousId: previous?.id, ProfileId: profileId },
    { skip: !open || !current || !previous || current.endedAt === previous.endedAt },
  )
  function pick(row: Session) {
    setSelected((items) =>
      items.some((item) => item.id === row.id)
        ? items.filter((item) => item.id !== row.id)
        : [...items, row].sort((a, b) => Date.parse(b.endedAt!) - Date.parse(a.endedAt!)),
    )
  }
  return (
    <details onToggle={(event) => setOpen(event.currentTarget.open)}>
      <summary className="chart-summary">Compare two sessions</summary>
      {open && <Picker profileId={profileId} selected={selected} pick={pick} />}
      {selected.length > 0 && (
        <Button kind="ghost" onClick={() => setSelected([])}>
          Clear selection ({selected.length})
        </Button>
      )}
      {open &&
        current &&
        previous &&
        (current.endedAt === previous.endedAt ? (
          <p>Choose sessions with different completion times.</p>
        ) : query.isError ? (
          <Failure error={query.error} retry={() => void query.refetch()} />
        ) : query.currentData ? (
          <Insights report={query.currentData} />
        ) : (
          <Skeleton label="Comparing sessions…" />
        ))}
    </details>
  )
}

export function ProgressDashboard({ profileId }: { profileId?: string }) {
  const query = useProgressQuery({ ProfileId: profileId })
  const report = query.currentData
  return (
    <Section
      title="Personal progress"
      subtitle="Completed sessions across your history. The date range above applies to charts and session history."
    >
      {query.isError ? (
        <Failure error={query.error} retry={() => void query.refetch()} />
      ) : !report ? (
        <Skeleton label="Loading personal progress…" />
      ) : (
        <div className="stack">
          <Insights report={report} />
          {report.current && (
            <>
              <ManualComparison profileId={profileId} />
              <Period title="This week vs last week" period={report.week} />
              <Period title="This month vs last month" period={report.month} />
              <Baselines report={report} />
              <details>
                <summary className="chart-summary">Highest productivity ratings</summary>
                {report.bestSessions.map((item) => (
                  <Link className="button ghost" key={item.id} to={'/sessions/' + item.id}>
                    {timestamp(item.startedAt)} · {rating(item.productivity)}
                  </Link>
                ))}
              </details>
              <details>
                <summary className="chart-summary">Personal patterns</summary>
                <p>
                  Exploratory associations within one profile. At least {report.patternMinimum}{' '}
                  valid pairs are required. These observations cannot establish cause and effect.
                </p>
                {report.patterns.length === 0 ? (
                  <p>No consistent association to show yet.</p>
                ) : (
                  report.patterns.map((pattern) => (
                    <p key={pattern.factor + pattern.outcome}>
                      {pattern.factor} and {pattern.outcome.toLowerCase()} · Spearman ρ{' '}
                      {signed.format(pattern.spearman)} · {pattern.count} sessions.{' '}
                      {pattern.interpretation}
                    </p>
                  ))
                )}
              </details>
            </>
          )}
        </div>
      )}
    </Section>
  )
}
