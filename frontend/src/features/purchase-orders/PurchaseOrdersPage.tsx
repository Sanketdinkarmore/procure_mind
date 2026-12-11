import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link, useSearchParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatDate, formatMoney, humanize } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { StatusBadge } from '../../components/StatusBadge'
import { listPurchaseOrders } from './purchaseOrdersApi'
import type { PurchaseOrderStatus } from '../../types/purchaseOrders'

const STATUS_FILTERS: (PurchaseOrderStatus | '')[] = [
  '',
  'DRAFT',
  'PENDING_APPROVAL',
  'APPROVED',
  'ISSUED',
  'PARTIALLY_RECEIVED',
  'FULLY_RECEIVED',
  'CANCELLED',
]

export function PurchaseOrdersPage() {
  const [searchParams, setSearchParams] = useSearchParams()
  const [search, setSearch] = useState(searchParams.get('search') ?? '')
  const [status, setStatus] = useState(searchParams.get('status') ?? '')
  const rfqId = searchParams.get('rfqId') ?? undefined
  const page = Number(searchParams.get('page') ?? '1')

  const query = useQuery({
    queryKey: ['purchase-orders', search, status, rfqId, page],
    queryFn: () => listPurchaseOrders({ search, status, rfqId, page, pageSize: 20 }),
  })

  const updateFilters = (next: { search?: string; status?: string }) => {
    const params = new URLSearchParams(searchParams)
    if (next.search !== undefined) {
      if (next.search) params.set('search', next.search)
      else params.delete('search')
    }
    if (next.status !== undefined) {
      if (next.status) params.set('status', next.status)
      else params.delete('status')
    }
    params.set('page', '1')
    setSearchParams(params)
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold text-slate-900">Purchase orders</h1>
          <p className="mt-1 text-sm text-slate-600">
            Orders generated from approved vendor selections, with approval, issuance and
            goods receipts.
          </p>
        </div>
        <div className="flex gap-2">
          <Link
            to="/invoices"
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
          >
            Invoices
          </Link>
          <Link
            to="/rfqs"
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
          >
            Go to RFQs
          </Link>
        </div>
      </div>

      <div className="flex flex-wrap gap-3">
        <input
          className="w-64 rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm"
          placeholder="Search PO number or vendor"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
          onBlur={() => updateFilters({ search })}
          onKeyDown={(event) => {
            if (event.key === 'Enter') updateFilters({ search })
          }}
        />
        <select
          className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm"
          value={status}
          onChange={(event) => {
            setStatus(event.target.value)
            updateFilters({ status: event.target.value })
          }}
        >
          {STATUS_FILTERS.map((value) => (
            <option key={value || 'all'} value={value}>
              {value ? humanize(value) : 'All statuses'}
            </option>
          ))}
        </select>
      </div>

      {query.isPending ? <LoadingBlock label="Loading purchase orders…" /> : null}
      {query.isError ? (
        <ErrorState
          message={
            query.error instanceof ApiError
              ? query.error.message
              : 'Could not load purchase orders.'
          }
        />
      ) : null}

      {query.data && query.data.items.length === 0 ? (
        <EmptyState
          title="No purchase orders yet"
          description="Compare quotations for an RFQ, select a vendor, then create a purchase order from the comparison page."
          action={
            <Link
              to="/rfqs"
              className="rounded-lg bg-sky-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-sky-800"
            >
              Open RFQs
            </Link>
          }
        />
      ) : null}

      {query.data && query.data.items.length > 0 ? (
        <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
          <table className="min-w-full divide-y divide-slate-200 text-sm">
            <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
              <tr>
                <th className="px-4 py-3">PO</th>
                <th className="px-4 py-3">Vendor</th>
                <th className="px-4 py-3">RFQ</th>
                <th className="px-4 py-3">Issue date</th>
                <th className="px-4 py-3">Expected</th>
                <th className="px-4 py-3 text-right">Total</th>
                <th className="px-4 py-3">Status</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {query.data.items.map((order) => (
                <tr key={order.id}>
                  <td className="px-4 py-3">
                    <Link
                      to={`/purchase-orders/${order.id}`}
                      className="font-medium text-sky-700 hover:underline"
                    >
                      {order.poNumber}
                    </Link>
                    {order.revisionNumber > 1 ? (
                      <span className="ml-2 text-xs text-slate-500">
                        rev {order.revisionNumber}
                      </span>
                    ) : null}
                  </td>
                  <td className="px-4 py-3 text-slate-700">{order.vendorName}</td>
                  <td className="px-4 py-3 text-slate-700">{order.rfqNumber || '—'}</td>
                  <td className="px-4 py-3 text-slate-700">{formatDate(order.issueDate)}</td>
                  <td className="px-4 py-3 text-slate-700">
                    {formatDate(order.expectedDeliveryDate)}
                  </td>
                  <td className="px-4 py-3 text-right font-medium text-slate-900">
                    {formatMoney(order.grandTotal, order.currencyCode)}
                  </td>
                  <td className="px-4 py-3">
                    <StatusBadge status={order.status} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : null}

      {query.data && query.data.totalPages > 1 ? (
        <div className="flex justify-end gap-2">
          <button
            type="button"
            disabled={page <= 1}
            className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm disabled:opacity-40"
            onClick={() => {
              const params = new URLSearchParams(searchParams)
              params.set('page', String(page - 1))
              setSearchParams(params)
            }}
          >
            Previous
          </button>
          <button
            type="button"
            disabled={page >= query.data.totalPages}
            className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm disabled:opacity-40"
            onClick={() => {
              const params = new URLSearchParams(searchParams)
              params.set('page', String(page + 1))
              setSearchParams(params)
            }}
          >
            Next
          </button>
        </div>
      ) : null}
    </div>
  )
}
