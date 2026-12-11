import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatDate, formatMoney } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { PriorityBadge, StatusBadge } from '../../components/StatusBadge'
import { listPurchaseRequests } from './procurementApi'

export function ApprovalsPage() {
  const query = useQuery({
    queryKey: ['purchase-requests', 'awaiting-my-action'],
    queryFn: () =>
      listPurchaseRequests({ awaitingMyAction: true, pageSize: 50 }),
  })

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-semibold text-slate-900">Approvals</h1>
        <p className="mt-1 text-sm text-slate-600">
          Purchase requests waiting for your decision at the current approval step.
        </p>
      </div>

      {query.isPending ? <LoadingBlock label="Loading approvals…" /> : null}

      {query.isError ? (
        <ErrorState
          message={
            query.error instanceof ApiError
              ? query.error.message
              : 'Could not load the approval queue.'
          }
        />
      ) : null}

      {query.data && query.data.items.length === 0 ? (
        <EmptyState
          title="Nothing to approve"
          description="No purchase requests are waiting for your decision right now."
        />
      ) : null}

      {query.data && query.data.items.length > 0 ? (
        <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">Request</th>
                  <th className="px-4 py-3">Department</th>
                  <th className="px-4 py-3">Status</th>
                  <th className="px-4 py-3">Priority</th>
                  <th className="px-4 py-3 text-right">Estimated total</th>
                  <th className="px-4 py-3">Needed by</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {query.data.items.map((request) => (
                  <tr key={request.id} className="hover:bg-sky-50/60">
                    <td className="px-4 py-3">
                      <Link
                        to={`/purchase-requests/${request.id}`}
                        className="font-medium text-slate-900 hover:text-sky-800 hover:underline"
                      >
                        {request.title}
                      </Link>
                      <p className="text-xs text-slate-500">
                        {request.requestNumber} · {request.requesterName}
                      </p>
                    </td>
                    <td className="px-4 py-3 text-slate-700">{request.departmentName}</td>
                    <td className="px-4 py-3">
                      <StatusBadge status={request.status} />
                    </td>
                    <td className="px-4 py-3">
                      <PriorityBadge priority={request.priority} />
                    </td>
                    <td className="px-4 py-3 text-right font-medium text-slate-900">
                      {formatMoney(request.estimatedTotal, request.currencyCode)}
                    </td>
                    <td className="px-4 py-3 text-slate-700">
                      {formatDate(request.requestedDeliveryDate)}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="border-t border-slate-200 px-4 py-3 text-sm text-slate-600">
            {query.data.totalCount} request{query.data.totalCount === 1 ? '' : 's'} awaiting your
            decision
          </p>
        </div>
      ) : null}
    </div>
  )
}
