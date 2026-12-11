import { useQuery } from '@tanstack/react-query'
import { Link, useParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatDate, formatMoney } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { StatusBadge } from '../../components/StatusBadge'
import { getQuotation } from './quotationsApi'
import { QuotationDocumentsSection } from './QuotationDocumentsSection'

export function QuotationDetailPage() {
  const { id } = useParams<{ id: string }>()

  const query = useQuery({
    queryKey: ['quotation', id],
    queryFn: () => getQuotation(id!),
    enabled: Boolean(id),
  })

  if (!id) return null
  if (query.isPending) return <LoadingBlock label="Loading quotation…" />
  if (query.isError || !query.data) {
    return (
      <ErrorState
        message={
          query.error instanceof ApiError
            ? query.error.message
            : 'Could not load quotation.'
        }
      />
    )
  }

  const quotation = query.data

  return (
    <div className="space-y-6">
      <div>
        <Link to={`/rfqs/${quotation.rfqId}`} className="text-sm text-sky-700 hover:underline">
          ← Back to RFQ
        </Link>
        <div className="mt-2 flex flex-wrap items-center gap-3">
          <h1 className="text-3xl font-semibold text-slate-900">
            {quotation.quotationNumber ?? 'Quotation'}
          </h1>
          <StatusBadge status={quotation.status} />
        </div>
        <p className="mt-1 text-sm text-slate-600">
          {quotation.legalName} ({quotation.vendorCode})
        </p>
      </div>

      <div className="grid gap-4 sm:grid-cols-3">
        <div className="rounded-2xl border border-slate-200 bg-white/80 p-4">
          <p className="text-xs uppercase tracking-wide text-slate-500">Quotation date</p>
          <p className="mt-1 text-lg font-semibold text-slate-900">{formatDate(quotation.quotationDate)}</p>
        </div>
        <div className="rounded-2xl border border-slate-200 bg-white/80 p-4">
          <p className="text-xs uppercase tracking-wide text-slate-500">Expiry date</p>
          <p className="mt-1 text-lg font-semibold text-slate-900">
            {quotation.expiryDate ? formatDate(quotation.expiryDate) : '—'}
          </p>
        </div>
        <div className="rounded-2xl border border-slate-200 bg-white/80 p-4">
          <p className="text-xs uppercase tracking-wide text-slate-500">Currency</p>
          <p className="mt-1 text-lg font-semibold text-slate-900">{quotation.currencyCode}</p>
        </div>
      </div>

      <section className="space-y-3">
        <h2 className="text-xl font-semibold text-slate-900">Items</h2>
        {quotation.items.length === 0 ? (
          <EmptyState title="No items" description="This quotation has no line items." />
        ) : (
          <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">Description</th>
                  <th className="px-4 py-3 text-right">Qty</th>
                  <th className="px-4 py-3 text-right">Unit price</th>
                  <th className="px-4 py-3 text-right">Tax %</th>
                  <th className="px-4 py-3 text-right">Discount</th>
                  <th className="px-4 py-3 text-right">Line total</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {quotation.items.map((item) => (
                  <tr key={item.id}>
                    <td className="px-4 py-3 text-slate-900">{item.description}</td>
                    <td className="px-4 py-3 text-right text-slate-700">{item.quantity}</td>
                    <td className="px-4 py-3 text-right text-slate-700">
                      {formatMoney(item.unitPrice, quotation.currencyCode)}
                    </td>
                    <td className="px-4 py-3 text-right text-slate-700">{item.taxRate}</td>
                    <td className="px-4 py-3 text-right text-slate-700">
                      {formatMoney(item.discount, quotation.currencyCode)}
                    </td>
                    <td className="px-4 py-3 text-right font-medium text-slate-900">
                      {formatMoney(item.lineTotal, quotation.currencyCode)}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <section className="grid gap-4 sm:grid-cols-2">
        <div className="rounded-2xl border border-slate-200 bg-white/80 p-4">
          <dl className="space-y-2 text-sm text-slate-700">
            <div className="flex justify-between"><dt>Subtotal</dt><dd>{formatMoney(quotation.subtotal, quotation.currencyCode)}</dd></div>
            <div className="flex justify-between"><dt>Tax total</dt><dd>{formatMoney(quotation.taxTotal, quotation.currencyCode)}</dd></div>
            <div className="flex justify-between"><dt>Discount total</dt><dd>{formatMoney(quotation.discountTotal, quotation.currencyCode)}</dd></div>
            <div className="flex justify-between font-semibold text-slate-900"><dt>Grand total</dt><dd>{formatMoney(quotation.grandTotal, quotation.currencyCode)}</dd></div>
          </dl>
        </div>
        <div className="rounded-2xl border border-slate-200 bg-white/80 p-4">
          <dl className="space-y-2 text-sm text-slate-700">
            <div><dt className="font-medium">Delivery days</dt><dd>{quotation.deliveryDays ?? '—'}</dd></div>
            <div><dt className="font-medium">Warranty months</dt><dd>{quotation.warrantyMonths ?? '—'}</dd></div>
            <div><dt className="font-medium">Payment terms</dt><dd>{quotation.paymentTerms ?? '—'}</dd></div>
            <div><dt className="font-medium">Received</dt><dd>{formatDate(quotation.createdAtUtc)}</dd></div>
          </dl>
        </div>
      </section>

      <QuotationDocumentsSection
        quotationId={quotation.id}
        currencyCode={quotation.currencyCode}
      />
    </div>
  )
}
