import { useQuery } from '@tanstack/react-query'
import { API_BASE } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { formatDate } from '../../lib/format'

export function AiUsagePage() {
  const query = useQuery({
    queryKey: ['ai', 'usage'],
    queryFn: async () => {
      const response = await fetch(`${API_BASE}/api/v1/ai/usage`, {
        headers: { Authorization: `Bearer ${getAccessToken() ?? ''}` },
      })
      if (!response.ok) throw new Error('Could not load AI usage.')
      return response.json() as Promise<{
        totalRuns: number
        totalInputTokens: number | null
        totalOutputTokens: number | null
        totalDurationMs: number
        providers: Array<{
          provider: string
          model: string
          runs: number
          passed: number
          needsReview: number
          failed: number
        }>
        recentRuns: Array<{
          id: string
          provider: string
          model: string
          status: string
          processingDurationMs: number
          createdAtUtc: string
        }>
      }>
    },
  })

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-semibold text-slate-900">AI usage</h1>
        <p className="mt-1 text-sm text-slate-600">Extraction runs and provider performance.</p>
      </div>

      {query.isLoading && <LoadingBlock />}
      {query.isError && <ErrorState message="Could not load AI usage." />}
      {query.data && (
        <>
          <div className="grid gap-3 sm:grid-cols-4">
            <div className="rounded-2xl border border-slate-200 bg-white p-4">
              <div className="text-xs text-slate-500">Runs</div>
              <div className="text-xl font-semibold">{query.data.totalRuns}</div>
            </div>
            <div className="rounded-2xl border border-slate-200 bg-white p-4">
              <div className="text-xs text-slate-500">Input tokens</div>
              <div className="text-xl font-semibold">{query.data.totalInputTokens ?? 0}</div>
            </div>
            <div className="rounded-2xl border border-slate-200 bg-white p-4">
              <div className="text-xs text-slate-500">Output tokens</div>
              <div className="text-xl font-semibold">{query.data.totalOutputTokens ?? 0}</div>
            </div>
            <div className="rounded-2xl border border-slate-200 bg-white p-4">
              <div className="text-xs text-slate-500">Duration (ms)</div>
              <div className="text-xl font-semibold">{query.data.totalDurationMs}</div>
            </div>
          </div>

          {query.data.providers.length === 0 ? (
            <EmptyState title="No AI runs yet" description="Run a quotation or invoice extraction to see usage." />
          ) : (
            <div className="overflow-x-auto rounded-2xl border border-slate-200 bg-white">
              <table className="min-w-full text-sm">
                <thead className="bg-slate-50 text-left text-slate-600">
                  <tr>
                    <th className="px-3 py-2">Provider</th>
                    <th className="px-3 py-2">Model</th>
                    <th className="px-3 py-2">Runs</th>
                    <th className="px-3 py-2">Passed</th>
                    <th className="px-3 py-2">Needs review</th>
                    <th className="px-3 py-2">Failed</th>
                  </tr>
                </thead>
                <tbody>
                  {query.data.providers.map((provider) => (
                    <tr key={provider.provider + provider.model} className="border-t border-slate-100">
                      <td className="px-3 py-2">{provider.provider}</td>
                      <td className="px-3 py-2">{provider.model}</td>
                      <td className="px-3 py-2">{provider.runs}</td>
                      <td className="px-3 py-2">{provider.passed}</td>
                      <td className="px-3 py-2">{provider.needsReview}</td>
                      <td className="px-3 py-2">{provider.failed}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}

          {query.data.recentRuns.length > 0 && (
            <section className="space-y-3">
              <h2 className="text-lg font-medium text-slate-900">Recent runs</h2>
              <div className="overflow-x-auto rounded-2xl border border-slate-200 bg-white">
                <table className="min-w-full text-sm">
                  <thead className="bg-slate-50 text-left text-slate-600">
                    <tr>
                      <th className="px-3 py-2">Started</th>
                      <th className="px-3 py-2">Provider</th>
                      <th className="px-3 py-2">Model</th>
                      <th className="px-3 py-2">Status</th>
                      <th className="px-3 py-2">Duration (ms)</th>
                    </tr>
                  </thead>
                  <tbody>
                    {query.data.recentRuns.map((run) => (
                      <tr key={run.id} className="border-t border-slate-100">
                        <td className="px-3 py-2">{formatDate(run.createdAtUtc)}</td>
                        <td className="px-3 py-2">{run.provider}</td>
                        <td className="px-3 py-2">{run.model}</td>
                        <td className="px-3 py-2">{run.status}</td>
                        <td className="px-3 py-2">{run.processingDurationMs}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>
          )}
        </>
      )}
    </div>
  )
}