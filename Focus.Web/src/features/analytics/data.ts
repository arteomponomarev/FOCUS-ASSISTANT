import { api, read } from '../../api/client'
import type { Model } from '../../api/client'
import { focusApi, queryRequest } from '../../api/state'

export type ReportQuery = { From?: string; To?: string; TimeZone?: string; ProfileId?: string }
export type ProgressQuery = { CurrentId?: string; PreviousId?: string; ProfileId?: string }
export const stateOrder = [
  'Focused',
  'Reading',
  'Neutral',
  'Distracted',
  'Idle',
  'Break',
  'Absent',
] as const satisfies Model['FocusStateType'][]

export const reports = {
  summary: (query: ReportQuery, signal?: AbortSignal) =>
    read(api.GET('/api/v1/analytics/summary', { params: { query }, signal })),
  statistics: (query: ReportQuery & { Period: Model['ReportPeriod'] }, signal?: AbortSignal) =>
    read(api.GET('/api/v1/analytics/statistics', { params: { query }, signal })),
  progress: (query: ProgressQuery, signal?: AbortSignal) =>
    read(
      api.GET('/api/v1/analytics/progress', {
        params: { query: { ...query, TimeZone: timeZone } },
        signal,
      }),
    ),
  research: (range: ReportQuery, Page: number, signal?: AbortSignal) =>
    read(
      api.GET('/api/v1/analytics/research/sessions', {
        params: { query: { ...range, Page, PageSize: 10, Sort: 'desc' } },
        signal,
      }),
    ),
}

const reportsApi = focusApi.injectEndpoints({
  endpoints: (build) => ({
    progress: build.query<Model['ProgressReport'], ProgressQuery>({
      queryFn: queryRequest(reports.progress),
      providesTags: ['Analytics'],
    }),
    summary: build.query<Awaited<ReturnType<typeof reports.summary>>, ReportQuery>({
      queryFn: queryRequest(reports.summary),
      providesTags: ['Analytics'],
    }),
    statistics: build.query<
      Awaited<ReturnType<typeof reports.statistics>>,
      ReportQuery & { Period: Model['ReportPeriod'] }
    >({
      queryFn: queryRequest(reports.statistics),
      providesTags: ['Analytics'],
    }),
    research: build.query<
      Awaited<ReturnType<typeof reports.research>>,
      { range: ReportQuery; page: number }
    >({
      queryFn: queryRequest(({ range, page }, signal) => reports.research(range, page, signal)),
      providesTags: ['Analytics'],
    }),
  }),
})

export const { useSummaryQuery, useStatisticsQuery, useResearchQuery, useProgressQuery } =
  reportsApi

export function estimateDistribution(seconds: Record<string, number>) {
  const total = stateOrder.reduce((sum, state) => sum + (seconds[state] ?? 0), 0)
  return stateOrder.map((state) => ({
    state,
    seconds: seconds[state] ?? 0,
    percent: total > 0 ? ((seconds[state] ?? 0) / total) * 100 : 0,
  }))
}

export const timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone
