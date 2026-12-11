import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { ApiError } from '../../lib/api'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { listVendors } from '../vendors/vendorsApi'
import { downloadVendorScorecardTrends, getVendorScorecardTrends } from './scorecardsApi'

function monthsAgo(count: number) {
  const date = new Date()
  date.setMonth(date.getMonth() - count)
  return date.toISOString().slice(0, 10)
}

export function VendorScorecardsPage() {
  const [from, setFrom] = useState(monthsAgo(12))
  const [to, setTo] = useState(new Date().toISOString().slice(0, 10))
  const [vendorId, setVendorId] = useState('')
  const [exporting, setExporting] = useState(false)
  const [exportError, setExportError] = useState<string | null>(null)

  const trendsQuery = useQuery({
    queryKey: ['vendor-scorecard-trends', from, to, vendorId],
    queryFn: () => getVendorScorecardTrends({ from, to, vendorId: vendorId || undefined }),
  })

  const vendorsQuery = useQuery({
    queryKey: ['vendors', 'scorecards'],
    queryFn: () => listVendors({ page: 1, pageSize: 200 }),
  })

  async function onExport() {
    setExporting(true)
    setExportError(null)
    try {
      await downloadVendorScorecardTrends({ from, to, vendorId: vendorId || undefined })
    } catch (error) {
      setExportError(error instanceof ApiError ? error.message : 'Could not export the report.')
    } finally {
      setExporting(false)
    }
  }

  const rows = trendsQuery.data?.rows ?? []

  const byVendor = rows.reduce<Record<string, typeof rows>>((groups, row) => {
    const key = `${row.vendorId}|${row.vendorName}`
    groups[key] = [...(groups[key] ?? []), row]
    return groups
  }, {})

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1 className="text-3xl font-semibold text-slate-900">Vendor scorecard trends</h1>
          <p className="mt-1 max-w-3xl text-sm text-slate-600">
            How each supplier behaves over time: on-time deliveries, how far invoices drift from the
            purchase order, and how many three-way match discrepancies appear each month.
          </p>
        </div>
        <button
          type="button"
          onClick={onExport}
          disabled={exporting || rows.length === 0}
          className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-60"
        >
          {exporting ? 'Exporting…' : 'Export CSV'}
        </button>
      </div>

      <div className="grid gap-3 rounded-2xl border border-slate-200 bg-white/80 p-4 sm:grid-cols-3">
        <label className="block text-sm font-medium text-slate-700">
          From
          <input
            type="date"
            className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 focus:border-sky-500 focus:outline-none focus:ring-2 focus:ring-sky-500/30"
            value={from}
            onChange={(event) => setFrom(event.target.value)}
          />
        </label>
        <label className="block text-sm font-medium text-slate-700">
          To
          <input
            type="date"
            className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 focus:border-sky-500 focus:outline-none focus:ring-2 focus:ring-sky-500/30"
            value={to}
            onChange={(event) => setTo(event.target.value)}
          />
        </label>
        <label className="block text-sm font-medium text-slate-700">
          Vendor
          <select
            className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 focus:border-sky-500 focus:outline-none focus:ring-2 focus:ring-sky-500/30"
            value={vendorId}
            onChange={(event) => setVendorId(event.target.value)}
          >
            <option value="">All vendors</option>
            {(vendorsQuery.data?.items ?? []).map((vendor) => (
              <option key={vendor.id} value={vendor.id}>
                {vendor.legalName}
              </option>
            ))}
          </select>
        </label>
      </div>

      {exportError ? (
        <div role="alert">
          <ErrorState message={exportError} />
        </div>
      ) : null}

      {trendsQuery.isPending ? (
        <LoadingBlock label="Loading scorecard trends…" />
      ) : trendsQuery.isError ? (
        <ErrorState
          message={
            trendsQuery.error instanceof ApiError
              ? trendsQuery.error.message
              : 'Could not load the scorecard trends.'
          }
        />
      ) : rows.length === 0 ? (
        <EmptyState
          title="No supplier activity in this period"
          description="Issue purchase orders and receive goods to build a scorecard."
        />
      ) : (
        <div className="space-y-6">
          {Object.entries(byVendor).map(([key, vendorRows]) => {
            const [id, name] = key.split('|')
            const latest = vendorRows[vendorRows.length - 1]
            return (
              <section key={id} className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
                <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-200 px-4 py-3">
                  <h2 className="text-base font-medium text-slate-900">{name}</h2>
                  <p className="text-xs text-slate-600">
                    Latest month: {latest.month} · on-time {latest.onTimeReceiptRate.toFixed(1)}% ·
                    variance {latest.averageInvoiceVariancePercent.toFixed(2)}% ·
                    discrepancies {latest.discrepancyCount}
                  </p>
                </div>
                <div className="overflow-x-auto">
                  <table className="min-w-full divide-y divide-slate-200 text-sm">
                    <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                      <tr>
                        <th className="px-4 py-2">Month</th>
                        <th className="px-4 py-2 text-right">POs</th>
                        <th className="px-4 py-2 text-right">Receipts</th>
                        <th className="px-4 py-2 text-right">On-time %</th>
                        <th className="px-4 py-2 text-right">Avg variance %</th>
                        <th className="px-4 py-2 text-right">Discrepancies</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-100">
                      {vendorRows.map((row) => (
                        <tr key={`${row.vendorId}-${row.month}`} className="hover:bg-sky-50/60">
                          <td className="px-4 py-2 font-medium text-slate-900">{row.month}</td>
                          <td className="px-4 py-2 text-right">{row.purchaseOrderCount}</td>
                          <td className="px-4 py-2 text-right">{row.receiptCount}</td>
                          <td className="px-4 py-2 text-right">{row.onTimeReceiptRate.toFixed(1)}</td>
                          <td className="px-4 py-2 text-right">
                            {row.averageInvoiceVariancePercent.toFixed(2)}
                          </td>
                          <td className="px-4 py-2 text-right">{row.discrepancyCount}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </section>
            )
          })}
        </div>
      )}
    </div>
  )
}
