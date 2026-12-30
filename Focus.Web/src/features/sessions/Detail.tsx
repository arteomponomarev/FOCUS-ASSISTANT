import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { useAppDispatch } from '../../app/hooks'
import type { Model } from '../../api/client'
import { Empty, Failure, Skeleton } from '../../ui/feedback'
import { clockLabel, duration, percent, rating, timestamp } from '../../ui/format'
import { Button, Dialog, PageTitle, Section } from '../../ui/primitives'
import { Completion } from './Completion'
import {
  sessionApi,
  sessionTitle,
  useCompleteSessionMutation,
  useTransitionSessionMutation,
} from './data'
import { Goals } from './Goals'
import { SessionActions } from './SessionActions'
import type { SessionAction } from './SessionActions'
import { Badge } from './SessionList'
import { Signals } from './Signals'
import { SessionInsights } from '../analytics/Progress'

function useElapsed(active: boolean, revision: number) {
  const [tick, setTick] = useState({ revision: 0, seconds: 0 })
  useEffect(() => {
    if (!active) return
    const start = performance.now()
    const id = window.setInterval(() => {
      setTick({ revision, seconds: (performance.now() - start) / 1000 })
    }, 1000)
    return () => window.clearInterval(id)
  }, [active, revision])
  return active && tick.revision === revision ? tick.seconds : 0
}

export default function Detail() {
  const dispatch = useAppDispatch()
  const { id = '' } = useParams()
  const valid = /^[a-f\d]{8}(-[a-f\d]{4}){3}-[a-f\d]{12}$/i.test(id)
  const [modal, setModal] = useState<'complete' | 'cancel'>()
  const query = sessionApi.endpoints.session.useQueryState(id, { skip: !valid })
  const session = query.currentData
  const watchLifecycle =
    session?.status === 'Planned' || session?.status === 'Active' || session?.status === 'Paused'
  const { refetch } = sessionApi.endpoints.session.useQuerySubscription(id, {
    skip: !valid,
    pollingInterval: watchLifecycle ? 4_000 : 0,
    skipPollingIfUnfocused: true,
  })
  const elapsed = useElapsed(session?.status === 'Active', query.fulfilledTimeStamp ?? 0)
  const [transitionSession, transition] = useTransitionSessionMutation()
  const [completeSession] = useCompleteSessionMutation()

  async function runTransition(action: 'start' | 'pause' | 'resume' | 'cancel') {
    const result = await transitionSession({ id, action })
    if ('error' in result) void refetch()
    else setModal(undefined)
  }

  function act(action: SessionAction) {
    transition.reset()
    if (action === 'complete' || action === 'cancel') setModal(action)
    else void runTransition(action)
  }

  async function complete(body: Model['CompleteSessionRequest']) {
    try {
      const completed = await completeSession({ id, body }).unwrap()
      dispatch(sessionApi.util.updateQueryData('session', id, () => completed))
      setModal(undefined)
    } catch (error) {
      void refetch()
      throw error
    }
  }

  if (!valid)
    return (
      <>
        <PageTitle title="Session unavailable" />
        <Empty
          title="This session link is invalid"
          action={
            <Link to="/sessions" className="button secondary">
              View session history
            </Link>
          }
        />
      </>
    )
  if (!session)
    return (
      <>
        <PageTitle title="Session details" />
        {query.isError ? (
          <Failure error={query.error} retry={() => void refetch()} />
        ) : (
          <Skeleton label="Loading session…" />
        )}
      </>
    )

  const activeTime = session.activeSeconds + elapsed
  return (
    <>
      <PageTitle
        title={sessionTitle(session)}
        action={
          <Link to="/sessions" className="button secondary">
            Session history
          </Link>
        }
      >
        Created {timestamp(session.createdAt)}
      </PageTitle>
      <div className="stack roomy">
        {query.isError && <Failure error={query.error} retry={() => void refetch()} />}
        <div className={session.status === 'Completed' ? 'session-result' : 'session-focus'}>
          {session.status !== 'Completed' && (
            <Section title="Focus timer" action={<Badge status={session.status} />}>
              <div className="timer-wrap">
                <div className="timer-value" aria-label="Active session time">
                  {clockLabel(activeTime)}
                </div>
                <p className="muted">
                  Active time · {duration(session.plannedDurationSeconds)} planned
                </p>
                <progress
                  value={Math.min(activeTime, session.plannedDurationSeconds)}
                  max={session.plannedDurationSeconds}
                  aria-label="Planned time progress"
                />
                <SessionActions
                  status={session.status}
                  busy={transition.isLoading}
                  onAction={act}
                />
                {transition.isError && !modal && <Failure error={transition.error} />}
              </div>
            </Section>
          )}
          <Section title={session.status === 'Completed' ? 'Completed session' : 'Session summary'}>
            <dl className="kv">
              <div>
                <dt>Active time</dt>
                <dd>{duration(activeTime)}</dd>
              </div>
              <div>
                <dt>Paused time</dt>
                <dd>{duration(session.pausedSeconds)}</dd>
              </div>
              <div>
                <dt>Concentration</dt>
                <dd>{rating(session.selfReportedConcentration)}</dd>
              </div>
              <div>
                <dt>Productivity</dt>
                <dd>{rating(session.selfReportedProductivity)}</dd>
              </div>
              <div>
                <dt>Goal completion</dt>
                <dd>
                  {session.goalStatistics.total
                    ? percent(session.goalStatistics.completionPercentage)
                    : '—'}
                </dd>
              </div>
            </dl>
            {session.reflection && (
              <div className="reflection">
                <h3>Reflection</h3>
                <p>{session.reflection}</p>
              </div>
            )}
          </Section>
        </div>
        {session.status === 'Completed' ? (
          <SessionInsights id={id} endedAt={session.endedAt}>
            <Goals session={session} />
          </SessionInsights>
        ) : (
          <Goals session={session} />
        )}
        <details className="card" open={watchLifecycle}>
          <summary className="chart-summary">Detailed metrics and signals</summary>
          <Signals key={id} id={id} status={session.status} endedAt={session.endedAt} />
        </details>
      </div>
      {modal === 'complete' && (
        <Completion session={session} close={() => setModal(undefined)} save={complete} />
      )}
      {modal === 'cancel' && (
        <Dialog
          title="Cancel session"
          close={() => setModal(undefined)}
          busy={transition.isLoading}
        >
          <div className="form-stack">
            <p>End this session with a cancelled status? It will remain in your history.</p>
            {transition.isError && <Failure error={transition.error} />}
            <div className="actions">
              <Button
                type="button"
                kind="danger"
                busy={transition.isLoading}
                onClick={() => void runTransition('cancel')}
              >
                Confirm cancellation
              </Button>
              <Button
                type="button"
                kind="secondary"
                disabled={transition.isLoading}
                onClick={() => setModal(undefined)}
              >
                Keep session
              </Button>
            </div>
          </div>
        </Dialog>
      )}
    </>
  )
}
