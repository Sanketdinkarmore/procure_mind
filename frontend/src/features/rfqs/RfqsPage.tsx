import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatDate, formatMoney } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { StatusBadge } from '../../components/StatusBadge'
import { useAuth } from '../auth/AuthContext'
import { MANAGE_ROLES, hasAnyRole } from '../../lib/roles'
import { listRfqs } from './rfqsApi'

const STATUS_OPTIONS = [
  { value: '', label: 'All statuses' },
  { value: 'DRAFT', label: 'Draft' },
  { value: 'ISSUED', label: 'Issued' },
  { value: 'RESPONSES_RECEIVED', label: 'Responses received' },
  { value: 'UNDER_EVALUATION', label: 'Under evaluation' },
  { value: 'CLOSED', label: 'Closed' },
  { value: 'CANCELLED', label: 'Cancelled' },
]

export function RfqsPage() {
  const { user } = useAuth()
  const canManage = hasAnyRole(user?.roles, MANAGE_ROLES)
  const [status, setStatus] = useState('')
  const [page, setPage] = useState(1)

  const query = useQuery({
    queryKey: ['rfqs', { status, page }],
    queryFn: () => listRfqs({ status: status || undefined, page, pageSize: 10 }),
  })

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-3xl font-semibold text-slate-900">RFQs</h1>
          <p className="mt-1 text-sm text-slate-600">
            Create RFQs from approved requests, invite vendors and track communication.
          </p>
        </div>
        {canManage ? (
          <Link
            to="/rfqs/new"
            className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800"
          >
            New RFQ
          </Link>
        ) : null}
      </div>

      <div className="flex flex-wrap gap-3 rounded-2xl border border-slate-200 bg-white/70 p-4">
        <label className="text-sm text-slate-700">
          <span className="mb-1 block font-medium">Status</span>
          <select
            className="rounded-lg border border-slate-300 bg-white px-3 py-2"
            value={status}
            onChange={(event) => {
              setStatus(event.target.value)
              setPage(1)
            }}
          >
            {STATUS_OPTIONS.map((option) => (
              <option key={option.value} value={option.value}>
                {option.label}
              </option>
            ))}
          </select>
        </label>
      </div>

      {query.isPending ? <LoadingBlock label="Loading RFQs…" /> : null}

      {query.isError ? (
        <ErrorState
          message={
            query.error instanceof ApiError
              ? query.error.message
              : 'Could not load RFQs.'
          }
        />
      ) : null}

      {query.data && query.data.items.length === 0 ? (
        <EmptyState
          title="No RFQs yet"
          description="Create an RFQ from an approved purchase request."
          action={
            canManage ? (
              <Link
                to="/rfqs/new"
                className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800"
              >
                New RFQ
              </Link>
            ) : undefined
          }
        />
      ) : null}

      {query.data && query.data.items.length > 0 ? (
        <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">RFQ</th>
                  <th className="px-4 py-3">Request</th>
                  <th className="px-4 py-3">Status</th>
                  <th className="px-4 py-3">Vendors</th>
                  <th className="px-4 py-3 text-right">Estimated value</th>
                  <th className="px-4 py-3">Closing</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {query.data.items.map((rfq) => (
                  <tr key={rfq.id} className="hover:bg-sky-50/60">
                    <td className="px-4 py-3">
                      <Link
                        to={`/rfqs/${rfq.id}`}
                        className="font-medium text-slate-900 hover:text-sky-800 hover:underline"
                      >
                        {rfq.rfqNumber}
                      </Link>
                    </td>
                    <td className="px-4 py-3 text-slate-700">
                      <p>{rfq.requestTitle}</p>
                      <p className="text-xs text-slate-500">{rfq.requestNumber}</p>
                    </td>
                    <td className="px-4 py-3">
                      <StatusBadge status={rfq.status} />
                    </td>
                    <td className="px-4 py-3 text-slate-700">{rfq.vendorCount}</td>
                    <td className="px-4 py-3 text-right font-medium text-slate-900">
                      {formatMoney(rfq.estimatedValue, rfq.currencyCode)}
                    </td>
                    <td className="px-4 py-3 text-slate-700">
                      {formatDate(rfq.closingDate)}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className="flex flex-wrap items-center justify-between gap-3 border-t border-slate-200 px-4 py-3 text-sm text-slate-600">
            <span>
              Page {query.data.page} of {Math.max(query.data.totalPages, 1)} ·{' '}
              {query.data.totalCount} RFQ{query.data.totalCount === 1 ? '' : 's'}
            </span>
            <div className="flex gap-2">
              <button
                type="button"
                className="rounded-lg border border-slate-300 px-3 py-1.5 font-medium text-slate-700 disabled:opacity-50"
                disabled={page <= 1}
                onClick={() => setPage((current) => Math.max(current - 1, 1))}
              >
                Previous
              </button>
              <button
                type="button"
                className="rounded-lg border border-slate-300 px-3 py-1.5 font-medium text-slate-700 disabled:opacity-50"
                disabled={page >= query.data.totalPages}
                onClick={() => setPage((current) => current + 1)}
              >
                Next
              </button>
            </div>
          </div>
        </div>
      ) : null}
    </div>
  )
}