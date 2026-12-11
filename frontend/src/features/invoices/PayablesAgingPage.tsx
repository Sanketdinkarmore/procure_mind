import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatDate, formatMoney } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { getInvoiceAging, sendOverdueReminders } from './agingApi'

const BUCKETS = [
  { key: 'CURRENT', label: 'Not yet due', tone: 'text-slate-900' },
  { key: '1-7', label: '1–7 days', tone: 'text-amber-700' },
  { key: '8-30', label: '8–30 days', tone: 'text-orange-700' },
  { key: '31-60', label: '31–60 days', tone: 'text-rose-700' },
  { key: '60+', label: '60+ days', tone: 'text-rose-800' },
]

export function PayablesAgingPage() {
  const queryClient = useQueryClient()
  const [asOf, setAsOf] = useState(new Date().toISOString().slice(0, 10))
  const [notice, setNotice] = useState<string | null>(null)

  const agingQuery = useQuery({
    queryKey: ['invoice-aging', asOf],
    queryFn: () => getInvoiceAging(asOf),
  })

  const remind = useMutation({
    mutationFn: sendOverdueReminders,
    onSuccess: (result) => {
      const amounts = Object.entries(result.overdueByCurrency)
        .map(([code, amount]) => formatMoney(amount, code))
        .join(' · ')

      setNotice(
        `Reminder queued for ${result.sent} vendor${result.sent === 1 ? '' : 's'}`
          + (amounts ? ` (${amounts} overdue). ` : '. ')
          + `${result.skipped} skipped (no email), ${result.failed} failed.`,
      )
      void queryClient.invalidateQueries({ queryKey: ['invoice-aging'] })
    },
    onError: (error) =>
      setNotice(error instanceof ApiError ? error.message : 'Could not send the reminders.'),
  })

  if (agingQuery.isPending) {
    return <LoadingBlock label="Calculating payables aging…" />
  }

  if (agingQuery.isError) {
    return (
      <ErrorState
        message={
          agingQuery.error instanceof ApiError
            ? agingQuery.error.message
            : 'Could not load the payables aging report.'
        }
      />
    )
  }

  const aging = agingQuery.data
  const currencies = aging.currencies.filter((currency) => currency.totalOutstanding > 0)
  const canRemind = currencies.some((currency) => currency.overdueCount > 0)

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1 className="text-3xl font-semibold text-slate-900">Payables aging</h1>
          <p className="mt-1 max-w-3xl text-sm text-slate-600">
            Approved invoices that still owe money, bucketed by how long they are past their due
            date. The due date is the invoice's own, falling back to 30 days after the invoice date.
            Totals are kept separate for each currency.
          </p>
        </div>
        <div className="flex flex-wrap items-end gap-3">
          <label className="block text-sm font-medium text-slate-700">
            As of
            <input
              type="date"
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 focus:border-sky-500 focus:outline-none focus:ring-2 focus:ring-sky-500/30"
              value={asOf}
              onChange={(event) => setAsOf(event.target.value)}
            />
          </label>
          <button
            type="button"
            disabled={remind.isPending || !canRemind}
            onClick={() => remind.mutate()}
            className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-50"
          >
            {remind.isPending ? 'Sending…' : 'Email overdue reminders'}
          </button>
        </div>
      </div>

      {notice ? (
        <div role="status" className="rounded-2xl border border-sky-200 bg-sky-50 p-4 text-sm text-sky-900">
          {notice}
        </div>
      ) : null}

      {currencies.length === 0 ? (
        <EmptyState
          title="Nothing outstanding"
          description="No approved invoice is awaiting payment as of the selected date."
        />
      ) : (
        currencies.map((currency) => (
          <section key={currency.currencyCode} className="space-y-3">
            <div className="flex flex-wrap items-baseline justify-between gap-2">
              <h2 className="text-lg font-semibold text-slate-900">{currency.currencyCode}</h2>
              <p className="text-sm text-slate-500">
                {currency.overdueCount} overdue invoice{currency.overdueCount === 1 ? '' : 's'}
              </p>
            </div>

            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-5">
              {BUCKETS.map((bucket) => (
                <div key={bucket.key} className="rounded-2xl border border-slate-200 bg-white/80 p-4">
                  <p className="text-xs font-medium uppercase tracking-wide text-slate-500">
                    {bucket.label}
                  </p>
                  <p className={`mt-2 text-xl font-semibold ${bucket.tone}`}>
                    {formatMoney(currency.bucketTotals[bucket.key] ?? 0, currency.currencyCode)}
                  </p>
                </div>
              ))}
            </div>

            <div className="grid gap-4 sm:grid-cols-2">
              <div className="rounded-2xl border border-slate-200 bg-white/80 p-4">
                <p className="text-xs font-medium uppercase tracking-wide text-slate-500">
                  Outstanding
                </p>
                <p className="mt-2 text-2xl font-semibold text-slate-900">
                  {formatMoney(currency.totalOutstanding, currency.currencyCode)}
                </p>
              </div>
              <div className="rounded-2xl border border-slate-200 bg-white/80 p-4">
                <p className="text-xs font-medium uppercase tracking-wide text-slate-500">Overdue</p>
                <p className="mt-2 text-2xl font-semibold text-rose-700">
                  {formatMoney(currency.totalOverdue, currency.currencyCode)}
                </p>
              </div>
            </div>
          </section>
        ))
      )}

      {aging.rows.length > 0 ? (
        <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">Invoice</th>
                  <th className="px-4 py-3">Vendor</th>
                  <th className="px-4 py-3">PO</th>
                  <th className="px-4 py-3">Due</th>
                  <th className="px-4 py-3 text-right">Days overdue</th>
                  <th className="px-4 py-3">Bucket</th>
                  <th className="px-4 py-3 text-right">Outstanding</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {aging.rows.map((row) => (
                  <tr key={row.invoiceId} className="hover:bg-sky-50/60">
                    <td className="px-4 py-3 font-medium text-slate-900">
                      <Link className="text-sky-800 hover:underline" to={`/invoices/${row.invoiceId}`}>
                        {row.invoiceNumber ?? 'Unnumbered invoice'}
                      </Link>
                    </td>
                    <td className="px-4 py-3">{row.vendorName}</td>
                    <td className="px-4 py-3">{row.poNumber ?? '—'}</td>
                    <td className="px-4 py-3">{formatDate(row.dueDate)}</td>
                    <td className={`px-4 py-3 text-right ${row.daysOverdue > 0 ? 'font-medium text-rose-700' : ''}`}>
                      {row.daysOverdue}
                    </td>
                    <td className="px-4 py-3">{row.bucket}</td>
                    <td className="px-4 py-3 text-right font-medium">
                      {formatMoney(row.outstandingAmount, row.currencyCode)}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      ) : null}
    </div>
  )
}
