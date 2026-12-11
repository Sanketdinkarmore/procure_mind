import { useMemo, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { useSearchParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatDateTime, humanize } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { downloadAuditLogs, getAuditFilterOptions, listAuditLogs } from './auditLogsApi'
import { listUsers } from './usersApi'
import type { AuditLogListQuery } from '../../types/audit'

const inputClass =
  'rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm focus:border-sky-500 focus:outline-none focus:ring-2 focus:ring-sky-500/30'

export function AuditLogsPage() {
  const [searchParams, setSearchParams] = useSearchParams()
  const [search, setSearch] = useState(searchParams.get('search') ?? '')
  const [exporting, setExporting] = useState(false)
  const [exportError, setExportError] = useState<string | null>(null)

  const filters: AuditLogListQuery = {
    search: searchParams.get('search') ?? undefined,
    entityType: searchParams.get('entityType') ?? undefined,
    action: searchParams.get('action') ?? undefined,
    actorUserId: searchParams.get('actorUserId') ?? undefined,
    entityId: searchParams.get('entityId') ?? undefined,
    from: searchParams.get('from') ?? undefined,
    to: searchParams.get('to') ?? undefined,
    page: Number(searchParams.get('page') ?? '1'),
    pageSize: 50,
  }

  const query = useQuery({
    queryKey: ['audit-logs', filters],
    queryFn: () => listAuditLogs(filters),
  })

  const optionsQuery = useQuery({
    queryKey: ['audit-log-filters'],
    queryFn: getAuditFilterOptions,
  })

  const usersQuery = useQuery({ queryKey: ['users'], queryFn: listUsers })

  const actions = useMemo(() => {
    const options = optionsQuery.data ?? []
    if (filters.entityType) {
      return options.find((option) => option.entityType === filters.entityType)?.actions ?? []
    }
    return Array.from(new Set(options.flatMap((option) => option.actions))).sort()
  }, [optionsQuery.data, filters.entityType])

  const updateFilters = (next: Partial<AuditLogListQuery>) => {
    const params = new URLSearchParams(searchParams)

    Object.entries(next).forEach(([key, value]) => {
      if (value) params.set(key, String(value))
      else params.delete(key)
    })

    params.set('page', '1')
    setSearchParams(params)
  }

  const changePage = (next: number) => {
    const params = new URLSearchParams(searchParams)
    params.set('page', String(next))
    setSearchParams(params)
  }

  async function onExport() {
    setExporting(true)
    setExportError(null)
    try {
      await downloadAuditLogs(filters)
    } catch (error) {
      setExportError(error instanceof ApiError ? error.message : 'Could not export the audit log.')
    } finally {
      setExporting(false)
    }
  }

  const hasFilters = Boolean(
    filters.search ||
      filters.entityType ||
      filters.action ||
      filters.actorUserId ||
      filters.entityId ||
      filters.from ||
      filters.to,
  )

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold text-slate-900">Audit logs</h1>
          <p className="mt-1 max-w-3xl text-sm text-slate-600">
            Append-only record of security-relevant and procurement actions. Filter by actor,
            entity, action or date, then export the filtered set to CSV for review.
          </p>
        </div>
        <button
          type="button"
          onClick={onExport}
          disabled={exporting}
          className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-60"
        >
          {exporting ? 'Exporting…' : 'Export CSV'}
        </button>
      </div>

      {exportError ? (
        <div role="alert">
          <ErrorState message={exportError} />
        </div>
      ) : null}

      <div className="grid gap-3 rounded-2xl border border-slate-200 bg-white/80 p-4 sm:grid-cols-2 lg:grid-cols-4">
        <input
          className={`${inputClass} lg:col-span-2`}
          placeholder="Search actor, action, entity, reason or correlation id"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
          onKeyDown={(event) => {
            if (event.key === 'Enter') updateFilters({ search })
          }}
        />

        <select
          className={inputClass}
          value={filters.entityType ?? ''}
          onChange={(event) =>
            updateFilters({ entityType: event.target.value || undefined, action: undefined })
          }
        >
          <option value="">All entity types</option>
          {(optionsQuery.data ?? []).map((option) => (
            <option key={option.entityType} value={option.entityType}>
              {humanize(option.entityType)}
            </option>
          ))}
        </select>

        <select
          className={inputClass}
          value={filters.action ?? ''}
          onChange={(event) => updateFilters({ action: event.target.value || undefined })}
        >
          <option value="">All actions</option>
          {actions.map((action) => (
            <option key={action} value={action}>
              {action}
            </option>
          ))}
        </select>

        <select
          className={inputClass}
          value={filters.actorUserId ?? ''}
          onChange={(event) => updateFilters({ actorUserId: event.target.value || undefined })}
        >
          <option value="">All actors</option>
          {(usersQuery.data ?? []).map((user) => (
            <option key={user.id} value={user.id}>
              {`${user.firstName} ${user.lastName}`.trim() || user.email}
            </option>
          ))}
        </select>

        <label className="flex items-center gap-2 text-xs font-medium uppercase tracking-wide text-slate-500">
          From
          <input
            type="date"
            className={`${inputClass} w-full`}
            value={filters.from ?? ''}
            onChange={(event) => updateFilters({ from: event.target.value || undefined })}
          />
        </label>

        <label className="flex items-center gap-2 text-xs font-medium uppercase tracking-wide text-slate-500">
          To
          <input
            type="date"
            className={`${inputClass} w-full`}
            value={filters.to ?? ''}
            onChange={(event) => updateFilters({ to: event.target.value || undefined })}
          />
        </label>

        <input
          className={inputClass}
          placeholder="Entity id (exact)"
          value={filters.entityId ?? ''}
          onChange={(event) => {
            const value = event.target.value.trim()
            if (value.length === 0 || value.length === 36) {
              updateFilters({ entityId: value || undefined })
            }
          }}
        />

        <div className="flex items-end gap-2">
          <button
            type="button"
            onClick={() => {
              setSearch('')
              setSearchParams(new URLSearchParams())
            }}
            disabled={!hasFilters}
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-40"
          >
            Clear filters
          </button>
        </div>
      </div>

      {query.isPending ? <LoadingBlock label="Loading audit logs…" /> : null}
      {query.isError ? (
        <ErrorState
          message={
            query.error instanceof ApiError ? query.error.message : 'Could not load audit logs.'
          }
        />
      ) : null}

      {query.data && query.data.items.length === 0 ? (
        <EmptyState
          title="No audit entries match"
          description="Try a different search term, actor, action or date range."
        />
      ) : null}

      {query.data && query.data.items.length > 0 ? (
        <div className="overflow-x-auto rounded-2xl border border-slate-200 bg-white/80">
          <table className="min-w-full divide-y divide-slate-200 text-sm">
            <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
              <tr>
                <th className="px-4 py-3">When</th>
                <th className="px-4 py-3">Actor</th>
                <th className="px-4 py-3">Action</th>
                <th className="px-4 py-3">Entity</th>
                <th className="px-4 py-3">Reason</th>
                <th className="px-4 py-3">Correlation</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {query.data.items.map((log) => (
                <tr key={log.id} className="hover:bg-sky-50/60">
                  <td className="whitespace-nowrap px-4 py-3 text-slate-700">
                    {formatDateTime(log.createdAtUtc)}
                  </td>
                  <td className="px-4 py-3 text-slate-700">{log.actorName}</td>
                  <td className="px-4 py-3 font-medium text-slate-900">{log.action}</td>
                  <td className="px-4 py-3 text-slate-700">
                    {humanize(log.entityType)}
                    {log.entityId ? (
                      <span className="ml-1 font-mono text-xs text-slate-400">
                        {log.entityId.slice(0, 8)}
                      </span>
                    ) : null}
                  </td>
                  <td className="px-4 py-3 text-slate-700">{log.reason ?? '—'}</td>
                  <td className="px-4 py-3 font-mono text-xs text-slate-500">
                    {log.correlationId ?? '—'}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : null}

      {query.data && query.data.totalPages > 1 ? (
        <div className="flex items-center justify-between text-sm text-slate-600">
          <span>
            {query.data.totalCount} entr{query.data.totalCount === 1 ? 'y' : 'ies'}
          </span>
          <div className="flex gap-2">
            <button
              type="button"
              disabled={(filters.page ?? 1) <= 1}
              className="rounded-lg border border-slate-300 px-3 py-1.5 disabled:opacity-40"
              onClick={() => changePage((filters.page ?? 1) - 1)}
            >
              Previous
            </button>
            <button
              type="button"
              disabled={(filters.page ?? 1) >= query.data.totalPages}
              className="rounded-lg border border-slate-300 px-3 py-1.5 disabled:opacity-40"
              onClick={() => changePage((filters.page ?? 1) + 1)}
            >
              Next
            </button>
          </div>
        </div>
      ) : null}
    </div>
  )
}
