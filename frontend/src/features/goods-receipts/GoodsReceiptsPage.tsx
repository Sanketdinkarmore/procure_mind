import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link, useSearchParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatDate } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { listGoodsReceipts } from '../purchase-orders/purchaseOrdersApi'

export function GoodsReceiptsPage() {
  const [searchParams, setSearchParams] = useSearchParams()
  const [search, setSearch] = useState(searchParams.get('search') ?? '')
  const page = Number(searchParams.get('page') ?? '1')

  const query = useQuery({
    queryKey: ['goods-receipts', searchParams.get('search') ?? '', page],
    queryFn: () =>
      listGoodsReceipts({
        search: searchParams.get('search') ?? '',
        page,
        pageSize: 20,
      }),
  })

  const applySearch = () => {
    const params = new URLSearchParams(searchParams)
    if (search) params.set('search', search)
    else params.delete('search')
    params.set('page', '1')
    setSearchParams(params)
  }

  const changePage = (next: number) => {
    const params = new URLSearchParams(searchParams)
    params.set('page', String(next))
    setSearchParams(params)
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-semibold text-slate-900">Goods receipts</h1>
        <p className="mt-1 text-sm text-slate-600">
          Deliveries recorded against purchase orders, including partial, damaged and rejected
          quantities.
        </p>
      </div>

      <div className="flex flex-wrap gap-3">
        <input
          className="w-72 rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm"
          placeholder="Search receipt or PO number"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
          onKeyDown={(event) => {
            if (event.key === 'Enter') applySearch()
          }}
        />
        <button
          type="button"
          onClick={applySearch}
          className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm hover:bg-slate-50"
        >
          Search
        </button>
      </div>

      {query.isPending ? <LoadingBlock label="Loading goods receipts…" /> : null}
      {query.isError ? (
        <ErrorState
          message={
            query.error instanceof ApiError
              ? query.error.message
              : 'Could not load goods receipts.'
          }
        />
      ) : null}

      {query.data && query.data.items.length === 0 ? (
        <EmptyState
          title="No goods receipts yet"
          description="Record a delivery from a purchase order to see it here."
        />
      ) : null}

      {query.data && query.data.items.length > 0 ? (
        <div className="overflow-x-auto rounded-2xl border border-slate-200 bg-white/80">
          <table className="min-w-full divide-y divide-slate-200 text-sm">
            <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
              <tr>
                <th className="px-4 py-3">Receipt</th>
                <th className="px-4 py-3">Purchase order</th>
                <th className="px-4 py-3">Received</th>
                <th className="px-4 py-3">Received by</th>
                <th className="px-4 py-3">Delivery ref</th>
                <th className="px-4 py-3 text-right">Lines</th>
                <th className="px-4 py-3 text-right">Accepted units</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {query.data.items.map((receipt) => {
                const accepted = receipt.lines.reduce(
                  (total, line) => total + line.acceptedQuantity,
                  0,
                )

                return (
                  <tr key={receipt.id}>
                    <td className="px-4 py-3 font-medium text-slate-900">
                      {receipt.receiptNumber}
                    </td>
                    <td className="px-4 py-3">
                      <Link
                        to={`/purchase-orders/${receipt.purchaseOrderId}`}
                        className="text-sky-700 hover:underline"
                      >
                        {receipt.poNumber}
                      </Link>
                    </td>
                    <td className="px-4 py-3 text-slate-700">
                      {formatDate(receipt.receivedDate)}
                    </td>
                    <td className="px-4 py-3 text-slate-700">{receipt.receivedByName}</td>
                    <td className="px-4 py-3 text-slate-700">
                      {receipt.deliveryReference ?? '—'}
                    </td>
                    <td className="px-4 py-3 text-right text-slate-700">{receipt.lines.length}</td>
                    <td className="px-4 py-3 text-right font-medium text-slate-900">
                      {accepted}
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
      ) : null}

      {query.data && query.data.totalPages > 1 ? (
        <div className="flex items-center justify-between text-sm text-slate-600">
          <span>
            {query.data.totalCount} receipt{query.data.totalCount === 1 ? '' : 's'}
          </span>
          <div className="flex gap-2">
            <button
              type="button"
              disabled={page <= 1}
              className="rounded-lg border border-slate-300 px-3 py-1.5 disabled:opacity-40"
              onClick={() => changePage(page - 1)}
            >
              Previous
            </button>
            <button
              type="button"
              disabled={page >= query.data.totalPages}
              className="rounded-lg border border-slate-300 px-3 py-1.5 disabled:opacity-40"
              onClick={() => changePage(page + 1)}
            >
              Next
            </button>
          </div>
        </div>
      ) : null}
    </div>
  )
}
