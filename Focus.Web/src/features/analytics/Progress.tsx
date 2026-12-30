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

const keyMeasures = ['Productivity', 'Concentration', 'Goal completion', 'Distracting apps']

function Highlights({ metrics, baseline = false }: { metrics: Metric[]; baseline?: boolean }) {
  return (
    <dl className="progress-highlights">
      {metrics
        .filter((item) => keyMeasures.includes(item.name))
        .map((item) => (
          <div key={item.name}>
            <dt>{item.name}</dt>
            {!baseline && <dd>{format(item.current, item.unit)}</dd>}
            <dd className="muted">
              {item.eligible
                ? change(item) + ' vs ' + format(item.previous, item.unit)
                : 'No comparison yet'}
            </dd>
            {baseline && item.historicalMean != null && (
              <dd className="muted">
                Similar sessions · {format(item.historicalMean, item.unit)} ({item.historicalCount})
              </dd>
            )}
          </div>
        ))}
    </dl>
  )
}

function Findings({ report }: { report: Report }) {
  return (
    <>
      {report.insights.length > 0 && (
        <div>
          <h3>Key findings</h3>
          <ul className="progress-notes">
            {report.insights.slice(0, 3).map((text) => (
              <li key={text}>{text}</li>
            ))}
          </ul>
        </div>
      )}
      <div className="progress-advice">
        <h3>What to try next</h3>
        <p>{report.recommendation}</p>
        {report.additionalRecommendations.map((text) => (
          <p key={text}>{text}</p>
        ))}
      </div>
    </>
  )
}

function Details({ report }: { report: Report }) {
  return (
    <details>
      <summary className="chart-summary">All session measures</summary>
      <p className="muted">
        Rates use observed minutes. Shares change in percentage points (pp). A dash means missing
        data or insufficient coverage. Window switches include changes within one app. Website
        switches and the purpose of pauses are unavailable. Gaze is the share of observed time with
        a face and screen-directed gaze.
      </p>
      <Comparison metrics={report.metrics} baseline />
      <Baselines report={report} />
      <Period title="Calendar week" period={report.week} />
      <Period title="Calendar month" period={report.month} />
    </details>
  )
}

export function Insights({ report, manual = false }: { report: Report; manual?: boolean }) {
  if (!report.current) return <p>{report.recommendation}</p>
  return (
    <div className="stack">
      <h3>Comparison</h3>
      <p className="muted">
        {timestamp(report.current.startedAt)}
        {report.previous && ' · Compared with ' + timestamp(report.previous.startedAt)}
      </p>
      <p>{report.comparisonNote}</p>
      {manual ? (
        <Comparison
          metrics={report.metrics.filter((item) => keyMeasures.includes(item.name))}
          baseline
        />
      ) : (
        <Highlights metrics={report.metrics} baseline />
      )}
      <Findings report={report} />
      <Details report={report} />
    </div>
  )
}

function ActivityBreakdown({ report }: { report: Report }) {
  const values = new Map(report.metrics.map((m) => [m.name, m.current]))
  const unknown = report.unknownActivityPercentage
  const unclassified = values.get('Unclassified apps')
  const rows = [
    ['Allowed', values.get('Allowed apps')],
    ['Distracting', values.get('Distracting apps')],
    ['Neutral', values.get('Neutral apps')],
    [
      'Unclassified',
      unclassified == null || unknown == null ? null : Math.max(0, unclassified - unknown),
    ],
    ['Unknown', unknown],
  ] as const
  const [expanded, setExpanded] = useState(false)
  const apps = report.applications
  return (
    <Section title="Activity breakdown" subtitle="Share of observed desktop time">
      {unknown == null ? (
        <p>No desktop activity was recorded for this session.</p>
      ) : (
        <>
          {values.get('Reading duration') != null && (
            <p>
              Estimated reading time · {duration(values.get('Reading duration')! * 60)}. Included in
              estimated focused time.
            </p>
          )}
          <div className="state-list">
            {rows.map(([name, value]) => (
              <div className="state-row" key={name}>
                <span>{name}</span>
                <span className="state-track" aria-hidden="true">
                  <span className="state-fill" style={{ width: (value ?? 0) + '%' }} />
                </span>
                <span>{format(value ?? null, 'percent')}</span>
              </div>
            ))}
          </div>
          <p className="muted">
            Unclassified apps have no matching rule. Unknown intervals have no process name.
          </p>
          {apps.length > 0 && (
            <>
              <h3>Applications and websites</h3>
              <dl className="progress-apps">
                {apps.slice(0, expanded ? apps.length : 3).map((app) => (
                  <div key={app.name}>
                    <dt>{app.name}</dt>
                    <dd>{duration(app.seconds)}</dd>
                  </div>
                ))}
              </dl>
              {apps.length > 3 && (
                <Button
                  kind="secondary"
                  aria-expanded={expanded}
                  onClick={() => setExpanded(!expanded)}
                >
                  {expanded ? 'Show fewer apps' : 'Show all ' + apps.length + ' apps'}
                </Button>
              )}
            </>
          )}
          <p className="muted">
            Only sites matched by a profile rule are listed separately. Other browser time is
            grouped by application.
          </p>
        </>
      )}
    </Section>
  )
}

export function SessionInsights({
  id,
  endedAt,
  children,
}: {
  id: string
  endedAt: string | null
  children: React.ReactNode
}) {
  const query = useProgressQuery({ CurrentId: id })
  const { refetch } = query
  useEffect(() => {
    // Let late Agent uploads settle without re-reading the whole history on each signals poll.
    if (!endedAt || Date.now() - Date.parse(endedAt) > 120_000) return
    const timer = window.setTimeout(() => void refetch(), 20_000)
    return () => window.clearTimeout(timer)
  }, [endedAt, refetch])
  return (
    <>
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
          <Insights report={query.currentData} />
        ) : (
          <Skeleton label="Loading insights…" />
        )}
      </Section>
      {children}
      {query.currentData && <ActivityBreakdown report={query.currentData} />}
    </>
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
          <Insights report={query.currentData} manual />
        ) : (
          <Skeleton label="Comparing sessions…" />
        ))}
    </details>
  )
}

export function progressHeadline(metrics: Metric[]) {
  const score = metrics.find((m) => m.name === 'Productivity')
  if (!score?.eligible || score.difference == null)
    return 'More rated sessions are needed to compare productivity.'
  const delta = score.difference
  const higher = delta >= 0.1
  const lower = delta <= -0.1
  if (
    (higher || lower) &&
    metrics.some(
      (item) =>
        item.eligible &&
        item.difference &&
        (item.name === 'Distracting apps'
          ? item.difference * delta > 0
          : item.difference * delta < 0),
    )
  )
    return 'Recent results are mixed.'
  if (higher) return 'You rated your productivity higher.'
  if (lower) return 'You rated your productivity lower.'
  return 'Your average productivity rating stayed steady.'
}

function RecentPerformance({ report }: { report: Report }) {
  const [days, setDays] = useState(7)
  const period = days === 7 ? report.recent7 : report.recent30
  const changes = period.metrics.filter(
    (m) =>
      m.eligible &&
      m.difference != null &&
      Math.abs(m.difference) >= (m.unit === 'points' ? 0.1 : 5),
  )
  return (
    <>
      <div className="row space-between">
        <h2>{progressHeadline(period.metrics)}</h2>
        <div className="actions" role="group" aria-label="Recent period">
          {[7, 30].map((n) => (
            <Button
              key={n}
              kind={days === n ? 'primary' : 'secondary'}
              aria-pressed={days === n}
              onClick={() => setDays(n)}
            >
              {n} days
            </Button>
          ))}
        </div>
      </div>
      <p className="muted">
        Last {days} days · {period.count} completed vs {period.previousCount} in the preceding{' '}
        {days} days. Each average needs two valid sessions.
      </p>
      <Highlights metrics={period.metrics} />
      <h3>What has changed?</h3>
      {changes.length ? (
        <ul className="progress-notes">
          {changes.slice(0, 3).map((m) => (
            <li key={m.name}>
              <strong>{m.name}</strong> · {format(m.previous, m.unit)} → {format(m.current, m.unit)}{' '}
              ({change(m)})
            </li>
          ))}
        </ul>
      ) : (
        <p>
          {period.metrics.some((m) => m.eligible)
            ? 'No large changes in the available measures.'
            : 'Complete more sessions to compare these periods.'}
        </p>
      )}
      <div className="progress-advice">
        <h3>For your next session</h3>
        <p>{period.recommendation ?? report.recommendation}</p>
        <small>
          {period.recommendation
            ? 'Based on the two ' + days + '-day periods'
            : 'Based on your latest session · ' + timestamp(report.current!.startedAt)}
        </small>
      </div>
    </>
  )
}

export function ProgressDashboard({
  profileId,
  children,
}: {
  profileId?: string
  children: React.ReactNode
}) {
  const query = useProgressQuery({ ProfileId: profileId })
  const report = query.currentData
  return (
    <>
      <Section title="Personal progress">
        {query.isError ? (
          <Failure error={query.error} retry={() => void query.refetch()} />
        ) : !report ? (
          <Skeleton label="Loading personal progress…" />
        ) : !report.current ? (
          <p>{report.recommendation}</p>
        ) : (
          <div className="stack">
            <RecentPerformance report={report} />
          </div>
        )}
      </Section>
      {children}
      {report?.current && (
        <Section title="Personal patterns">
          <p className="muted">
            Within one profile. At least {report.patternMinimum} valid pairs are required.
            Associations cannot establish cause and effect.
          </p>
          {report.patterns.length === 0 ? (
            <p>No consistent association to show yet.</p>
          ) : (
            report.patterns.slice(0, 3).map((pattern) => (
              <p key={pattern.factor + pattern.outcome}>
                {pattern.factor} and {pattern.outcome.toLowerCase()} · Spearman ρ{' '}
                {signed.format(pattern.spearman)} · {pattern.count} sessions.{' '}
                {pattern.interpretation}
              </p>
            ))
          )}
          <details>
            <summary className="chart-summary">Latest session and personal averages</summary>
            <Insights report={report} />
            <p className="muted">
              {report.level} · {report.historyCount} earlier sessions
            </p>
          </details>
          <ManualComparison profileId={profileId} />
          <details>
            <summary className="chart-summary">Highest productivity ratings</summary>
            {report.bestSessions.map((item) => (
              <Link className="button ghost" key={item.id} to={'/sessions/' + item.id}>
                {timestamp(item.startedAt)} · {rating(item.productivity)}
              </Link>
            ))}
          </details>
        </Section>
      )}
    </>
  )
}
