import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link, useSearchParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatDate, formatMoney } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { listPayments } from './paymentsApi'

export function PaymentsPage() {
  const [searchParams, setSearchParams] = useSearchParams()
  const [search, setSearch] = useState(searchParams.get('search') ?? '')
  const page = Number(searchParams.get('page') ?? '1')

  const query = useQuery({
    queryKey: ['payments', searchParams.get('search') ?? '', page],
    queryFn: () =>
      listPayments({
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
        <h1 className="text-2xl font-semibold text-slate-900">Payments</h1>
        <p className="mt-1 text-sm text-slate-600">
          Every payment recorded against a vendor invoice. Payments are tracked, not
          transferred — there is no bank integration.
        </p>
      </div>

      <div className="flex flex-wrap gap-3">
        <input
          className="w-72 rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm"
          placeholder="Search reference, invoice or vendor"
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

      {query.isPending ? <LoadingBlock label="Loading payments…" /> : null}
      {query.isError ? (
        <ErrorState
          message={
            query.error instanceof ApiError ? query.error.message : 'Could not load payments.'
          }
        />
      ) : null}

      {query.data && query.data.items.length === 0 ? (
        <EmptyState
          title="No payments recorded"
          description="Record a payment from an approved invoice to see it in this register."
        />
      ) : null}

      {query.data && query.data.items.length > 0 ? (
        <div className="overflow-x-auto rounded-2xl border border-slate-200 bg-white/80">
          <table className="min-w-full divide-y divide-slate-200 text-sm">
            <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
              <tr>
                <th className="px-4 py-3">Date</th>
                <th className="px-4 py-3">Reference</th>
                <th className="px-4 py-3">Invoice</th>
                <th className="px-4 py-3">Vendor</th>
                <th className="px-4 py-3">PO</th>
                <th className="px-4 py-3">Method</th>
                <th className="px-4 py-3">Recorded by</th>
                <th className="px-4 py-3 text-right">Amount</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {query.data.items.map((payment) => (
                <tr key={payment.id}>
                  <td className="px-4 py-3 text-slate-700">{formatDate(payment.paymentDate)}</td>
                  <td className="px-4 py-3 font-medium text-slate-900">
                    {payment.paymentReference}
                  </td>
                  <td className="px-4 py-3">
                    <Link
                      to={`/invoices/${payment.invoiceId}`}
                      className="text-sky-700 hover:underline"
                    >
                      {payment.invoiceNumber ?? 'Unnumbered invoice'}
                    </Link>
                  </td>
                  <td className="px-4 py-3 text-slate-700">{payment.vendorName}</td>
                  <td className="px-4 py-3 text-slate-700">
                    {payment.purchaseOrderId ? (
                      <Link
                        to={`/purchase-orders/${payment.purchaseOrderId}`}
                        className="text-sky-700 hover:underline"
                      >
                        {payment.poNumber}
                      </Link>
                    ) : (
                      '—'
                    )}
                  </td>
                  <td className="px-4 py-3 text-slate-700">{payment.paymentMethod}</td>
                  <td className="px-4 py-3 text-slate-700">{payment.recordedByName}</td>
                  <td className="px-4 py-3 text-right font-medium text-slate-900">
                    {formatMoney(payment.amount, payment.currencyCode)}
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
            {query.data.totalCount} payment{query.data.totalCount === 1 ? '' : 's'}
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
