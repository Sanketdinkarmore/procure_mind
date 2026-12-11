import { useMemo, useState, type ReactNode } from 'react'
import { useQuery } from '@tanstack/react-query'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { BarList, ChartCard, StatTiles, TrendChart } from '../../components/Charts'
import {
  downloadReport,
  getDiscrepancyReport,
  getSpendingReport,
  getVendorPerformanceReport,
  type SpendingReportRow,
  type VendorPerformanceRow,
} from './reportsApi'

type Tab = 'spending' | 'vendors' | 'discrepancies'

const tabs: { value: Tab; label: string }[] = [
  { value: 'spending', label: 'Spending' },
  { value: 'vendors', label: 'Vendor performance' },
  { value: 'discrepancies', label: 'Discrepancies' },
]

const number = new Intl.NumberFormat('en-IN', { maximumFractionDigits: 2 })
const compact = new Intl.NumberFormat('en-IN', {
  notation: 'compact',
  maximumFractionDigits: 1,
})
const percent = (value: number) => `${value.toFixed(1)}%`

function monthLabel(month: string) {
  const [year, monthPart] = month.split('-')
  if (!year || !monthPart) return month
  const date = new Date(Number(year), Number(monthPart) - 1, 1)
  return date.toLocaleDateString('en-IN', { month: 'short', year: '2-digit' })
}

function byMonth(rows: SpendingReportRow[]) {
  const map = new Map<string, { ordered: number; billed: number; paid: number }>()
  for (const row of rows) {
    const entry = map.get(row.month) ?? { ordered: 0, billed: 0, paid: 0 }
    entry.ordered += row.totalAmount
    entry.billed += row.billedAmount
    entry.paid += row.paidAmount
    map.set(row.month, entry)
  }
  return [...map.entries()].sort(([a], [b]) => a.localeCompare(b))
}

function byVendor(rows: SpendingReportRow[]) {
  const map = new Map<string, { ordered: number; outstanding: number }>()
  for (const row of rows) {
    const entry = map.get(row.vendorName) ?? { ordered: 0, outstanding: 0 }
    entry.ordered += row.totalAmount
    entry.outstanding += row.outstandingAmount
    map.set(row.vendorName, entry)
  }
  return [...map.entries()].sort(([, a], [, b]) => b.ordered - a.ordered)
}

export function ReportsPage() {
  const [tab, setTab] = useState<Tab>('spending')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')

  const spending = useQuery({
    queryKey: ['reports', 'spending', from, to],
    queryFn: () => getSpendingReport({ from: from || undefined, to: to || undefined }),
    enabled: tab === 'spending',
  })
  const vendors = useQuery({
    queryKey: ['reports', 'vendors', from, to],
    queryFn: () => getVendorPerformanceReport({ from: from || undefined, to: to || undefined }),
    enabled: tab === 'vendors',
  })
  const discrepancies = useQuery({
    queryKey: ['reports', 'discrepancies', from, to],
    queryFn: () => getDiscrepancyReport({ from: from || undefined, to: to || undefined }),
    enabled: tab === 'discrepancies',
  })

  const months = useMemo(
    () => (spending.data ? byMonth(spending.data.rows) : []),
    [spending.data],
  )
  const allVendors = useMemo(
    () => (spending.data ? byVendor(spending.data.rows) : []),
    [spending.data],
  )
  const vendorSpend = useMemo(() => allVendors.slice(0, 8), [allVendors])

  const shares = useMemo(() => {
    const data = spending.data
    if (!data) return { paidPct: 0, outstandingPct: 0, topShare: 0 }
    const billed = data.totalBilled || 0
    const topTotal = vendorSpend.reduce((total, [, value]) => total + value.ordered, 0)
    return {
      paidPct: billed > 0 ? Math.round((data.totalPaid / billed) * 100) : 0,
      outstandingPct: billed > 0 ? Math.round((data.totalOutstanding / billed) * 100) : 0,
      topShare: data.totalAmount > 0 ? Math.round((topTotal / data.totalAmount) * 100) : 0,
    }
  }, [spending.data, vendorSpend])

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-3xl font-semibold text-slate-900">Reports</h1>
          <p className="mt-1 text-sm text-slate-600">
            Spending, vendor performance and discrepancy analytics for the selected period.
          </p>
        </div>
        <div className="flex flex-col items-end gap-1">
          {spending.isFetching && !spending.isPending ? (
            <span className="text-xs text-slate-500">Updating…</span>
          ) : null}
          <ReportExportButtons
            path={
              tab === 'spending'
                ? '/api/v1/reports/spending/export'
                : tab === 'vendors'
                  ? '/api/v1/reports/vendors/performance/export'
                  : '/api/v1/reports/discrepancies/export'
            }
            from={from}
            to={to}
          />
        </div>
      </div>

      <div className="flex flex-wrap items-end justify-between gap-3 rounded-2xl border border-slate-200 bg-white/80 p-4">
        <div className="flex flex-wrap items-center gap-2">
          {tabs.map((item) => (
            <button
              key={item.value}
              type="button"
              onClick={() => setTab(item.value)}
              aria-pressed={tab === item.value}
              className={`rounded-lg px-3 py-1.5 text-sm font-medium transition ${
                tab === item.value
                  ? 'bg-sky-700 text-white'
                  : 'bg-slate-100 text-slate-700 hover:bg-slate-200'
              }`}
            >
              {item.label}
            </button>
          ))}
        </div>
        <div className="flex flex-wrap items-center gap-3 text-sm text-slate-700">
          <label className="flex items-center gap-2">
            From
            <input
              type="date"
              value={from}
              onChange={(event) => setFrom(event.target.value)}
              className="rounded border border-slate-300 px-2 py-1"
            />
          </label>
          <label className="flex items-center gap-2">
            To
            <input
              type="date"
              value={to}
              onChange={(event) => setTo(event.target.value)}
              className="rounded border border-slate-300 px-2 py-1"
            />
          </label>
          {from || to ? (
            <button
              type="button"
              onClick={() => {
                setFrom('')
                setTo('')
              }}
              className="rounded-lg border border-slate-300 px-2.5 py-1 text-slate-600 hover:bg-slate-50"
            >
              Last 12 months
            </button>
          ) : null}
        </div>
      </div>

      {tab === 'spending' && (
        <section className="space-y-4">
          {spending.isPending && <LoadingBlock label="Loading the spending report…" />}
          {spending.isError && <ErrorState message="Could not load the spending report." />}
          {spending.data && spending.data.rows.length === 0 && (
            <EmptyState
              title="No spending data"
              description="No purchase orders were issued in the selected range."
            />
          )}
          {spending.data && spending.data.rows.length > 0 && (
            <>
              <StatTiles
                tiles={[
                  { label: 'Ordered', value: number.format(spending.data.totalAmount), hint: 'Purchase order value' },
                  { label: 'Billed', value: number.format(spending.data.totalBilled), hint: 'Invoice value received' },
                  {
                    label: 'Paid',
                    value: number.format(spending.data.totalPaid),
                    hint: `Payments recorded · ${shares.paidPct}% of billed`,
                  },
                  {
                    label: 'Outstanding',
                    value: number.format(spending.data.totalOutstanding),
                    hint: `Not yet paid · ${shares.outstandingPct}% of billed`,
                  },
                ]}
              />

              <div className="grid items-start gap-4 lg:grid-cols-2">
                <ChartCard
                  title="Monthly spend trend"
                  description={
                    months.length === 1
                      ? 'Only one month has data in this period, so the values show as bars. A trend line appears when more months have data.'
                      : 'Ordered, billed and paid amounts by month.'
                  }
                >
                  <TrendChart
                    labels={months.map(([month]) => monthLabel(month))}
                    series={[
                      { name: 'Billed', values: months.map(([, value]) => value.billed) },
                      { name: 'Paid', values: months.map(([, value]) => value.paid) },
                      { name: 'Ordered', values: months.map(([, value]) => value.ordered) },
                    ]}
                    format={(value) => compact.format(value)}
                  />
                </ChartCard>

                <ChartCard
                  title="Top vendors by ordered spend"
                  description="The eight largest suppliers in this period."
                  note={
                    allVendors.length > 0
                      ? `Top ${vendorSpend.length} of ${allVendors.length} vendors account for ${shares.topShare}% of ordered spend.`
                      : undefined
                  }
                >
                  <BarList
                    points={vendorSpend.map(([name, value]) => ({
                      label: name,
                      value: value.ordered,
                    }))}
                    format={(value) => number.format(value)}
                  />
                </ChartCard>
              </div>

              <Details title="Spending details">
                <table className="min-w-full text-sm">
                  <thead className="bg-slate-50 text-left text-xs uppercase tracking-wide text-slate-500">
                    <tr>
                      <th className="px-3 py-2">Month</th>
                      <th className="px-3 py-2">Vendor</th>
                      <th className="px-3 py-2">POs</th>
                      <th className="px-3 py-2">Invoices</th>
                      <th className="px-3 py-2 text-right">Billed</th>
                      <th className="px-3 py-2 text-right">Ordered</th>
                      <th className="px-3 py-2 text-right">Paid</th>
                      <th className="px-3 py-2 text-right">Outstanding</th>
                    </tr>
                  </thead>
                  <tbody>
                    {spending.data.rows.map((row, index) => (
                      <tr
                        key={`${row.month}-${row.vendorId ?? row.vendorName}-${index}`}
                        className="border-t border-slate-100 hover:bg-slate-50/70"
                      >
                        <td className="px-3 py-2">{monthLabel(row.month)}</td>
                        <td className="px-3 py-2">{row.vendorName}</td>
                        <td className="px-3 py-2">{row.purchaseOrderCount}</td>
                        <td className="px-3 py-2">{row.invoiceCount}</td>
                        <td className="px-3 py-2 text-right tabular-nums">{number.format(row.billedAmount)}</td>
                        <td className="px-3 py-2 text-right tabular-nums">{number.format(row.totalAmount)}</td>
                        <td className="px-3 py-2 text-right tabular-nums">{number.format(row.paidAmount)}</td>
                        <td className="px-3 py-2 text-right tabular-nums">{number.format(row.outstandingAmount)}</td>
                      </tr>
                    ))}
                  </tbody>
                  <tfoot className="border-t border-slate-200 bg-slate-50 font-medium text-slate-900">
                    <tr>
                      <td className="px-3 py-2" colSpan={4}>
                        Total
                      </td>
                      <td className="px-3 py-2 text-right tabular-nums">{number.format(spending.data.totalBilled)}</td>
                      <td className="px-3 py-2 text-right tabular-nums">{number.format(spending.data.totalAmount)}</td>
                      <td className="px-3 py-2 text-right tabular-nums">{number.format(spending.data.totalPaid)}</td>
                      <td className="px-3 py-2 text-right tabular-nums">{number.format(spending.data.totalOutstanding)}</td>
                    </tr>
                  </tfoot>
                </table>
              </Details>

              <p className="px-1 text-xs text-slate-500">
                Amounts have no currency symbol because the report adds orders in different
                currencies together. Treat the totals as indicative.
              </p>
            </>
          )}
        </section>
      )}

      {tab === 'vendors' && (
        <section className="space-y-4">
          {vendors.isPending && <LoadingBlock label="Loading vendor performance…" />}
          {vendors.isError && <ErrorState message="Could not load vendor performance." />}
          {vendors.data && vendors.data.rows.length === 0 && (
            <EmptyState
              title="No vendor data"
              description="No purchase orders in the selected range."
            />
          )}
          {vendors.data && vendors.data.rows.length > 0 && (
            <>
              <VendorSummary rows={vendors.data.rows} />

              <div className="grid gap-4 lg:grid-cols-2">
                <ChartCard
                  title="On-time receipt rate"
                  description="Share of receipts delivered by the expected date."
                >
                  <BarList
                    points={[...vendors.data.rows]
                      .sort((a, b) => b.onTimeReceiptRate - a.onTimeReceiptRate)
                      .slice(0, 8)
                      .map((row) => ({
                        label: row.vendorName,
                        value: row.onTimeReceiptRate,
                      }))}
                    format={percent}
                    accent="bg-teal-600"
                  />
                </ChartCard>

                <ChartCard
                  title="Invoice variance by vendor"
                  description="Average absolute difference between billed and ordered value."
                >
                  <BarList
                    points={[...vendors.data.rows]
                      .sort((a, b) => b.averageInvoiceVariancePercent - a.averageInvoiceVariancePercent)
                      .slice(0, 8)
                      .map((row) => ({
                        label: row.vendorName,
                        value: row.averageInvoiceVariancePercent,
                      }))}
                    format={percent}
                    accent="bg-amber-500"
                  />
                </ChartCard>
              </div>

              <Details title="Vendor performance details">
                <table className="min-w-full text-sm">
                  <thead className="bg-slate-50 text-left text-slate-600">
                    <tr>
                      <th className="px-3 py-2">Vendor</th>
                      <th className="px-3 py-2">POs</th>
                      <th className="px-3 py-2">Receipts</th>
                      <th className="px-3 py-2">On-time</th>
                      <th className="px-3 py-2">Avg variance</th>
                      <th className="px-3 py-2">Discrepancies</th>
                      <th className="px-3 py-2">Matched invoices</th>
                    </tr>
                  </thead>
                  <tbody>
                    {vendors.data.rows.map((row) => (
                      <tr key={row.vendorId} className="border-t border-slate-100">
                        <td className="px-3 py-2">{row.vendorName}</td>
                        <td className="px-3 py-2">{row.purchaseOrderCount}</td>
                        <td className="px-3 py-2">{row.receiptCount}</td>
                        <td className="px-3 py-2 tabular-nums">{percent(row.onTimeReceiptRate)}</td>
                        <td className="px-3 py-2 tabular-nums">{percent(row.averageInvoiceVariancePercent)}</td>
                        <td className="px-3 py-2">{row.discrepancyCount}</td>
                        <td className="px-3 py-2">{row.matchedInvoiceCount}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </Details>
            </>
          )}
        </section>
      )}

      {tab === 'discrepancies' && (
        <section className="space-y-4">
          {discrepancies.isPending && <LoadingBlock label="Loading discrepancies…" />}
          {discrepancies.isError && <ErrorState message="Could not load discrepancies." />}
          {discrepancies.data && discrepancies.data.rows.length === 0 && (
            <EmptyState
              title="No discrepancies"
              description="No invoice discrepancies were recorded in the selected range."
            />
          )}
          {discrepancies.data && discrepancies.data.rows.length > 0 && (
            <>
              <StatTiles
                tiles={[
                  { label: 'Discrepancies', value: number.format(discrepancies.data.totalCount) },
                  { label: 'Resolved', value: number.format(discrepancies.data.totalResolved) },
                  {
                    label: 'Open',
                    value: number.format(
                      discrepancies.data.totalCount - discrepancies.data.totalResolved,
                    ),
                    hint: 'Needs procurement or vendor follow-up',
                  },
                  {
                    label: 'Affected invoices',
                    value: number.format(
                      new Set(discrepancies.data.rows.map((row) => row.invoiceId)).size,
                    ),
                  },
                ]}
              />

              <div className="grid gap-4 lg:grid-cols-2">
                <ChartCard title="By severity" description="Open and resolved discrepancies per severity.">
                  <BarList
                    points={sumBy(discrepancies.data.rows, (row) => row.severity).map(([label, value]) => ({
                      label,
                      value,
                    }))}
                    format={(value) => number.format(value)}
                    accent="bg-rose-500"
                  />
                </ChartCard>

                <ChartCard title="By type" description="Where matching failed most often.">
                  <BarList
                    points={sumBy(discrepancies.data.rows, (row) => row.type).map(([label, value]) => ({
                      label,
                      value,
                    }))}
                    format={(value) => number.format(value)}
                    accent="bg-indigo-500"
                  />
                </ChartCard>
              </div>

              <Details title="Discrepancy details">
                <table className="min-w-full text-sm">
                  <thead className="bg-slate-50 text-left text-slate-600">
                    <tr>
                      <th className="px-3 py-2">Invoice</th>
                      <th className="px-3 py-2">Vendor</th>
                      <th className="px-3 py-2">Type</th>
                      <th className="px-3 py-2">Severity</th>
                      <th className="px-3 py-2">Count</th>
                      <th className="px-3 py-2">Resolved</th>
                    </tr>
                  </thead>
                  <tbody>
                    {discrepancies.data.rows.map((row, index) => (
                      <tr key={`${row.invoiceId}-${row.type}-${index}`} className="border-t border-slate-100">
                        <td className="px-3 py-2">{row.invoiceNumber}</td>
                        <td className="px-3 py-2">{row.vendorName}</td>
                        <td className="px-3 py-2">{row.type}</td>
                        <td className="px-3 py-2">{row.severity}</td>
                        <td className="px-3 py-2">{row.count}</td>
                        <td className="px-3 py-2">{row.resolvedCount}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </Details>
            </>
          )}
        </section>
      )}
    </div>
  )
}

function sumBy<T>(rows: T[], key: (row: T) => string) {
  const map = new Map<string, number>()
  for (const row of rows) {
    const value = key(row)
    map.set(value, (map.get(value) ?? 0) + 1)
  }
  return [...map.entries()].sort(([, a], [, b]) => b - a)
}

function VendorSummary({ rows }: { rows: VendorPerformanceRow[] }) {
  const receipts = rows.reduce((total, row) => total + row.receiptCount, 0)
  const weightedOnTime =
    receipts === 0
      ? 0
      : rows.reduce((total, row) => total + row.onTimeReceiptRate * row.receiptCount, 0) / receipts
  const discrepancies = rows.reduce((total, row) => total + row.discrepancyCount, 0)

  return (
    <StatTiles
      tiles={[
        { label: 'Vendors', value: number.format(rows.length) },
        { label: 'Receipts', value: number.format(receipts) },
        { label: 'Weighted on-time', value: percent(weightedOnTime), hint: 'Across all receipts' },
        { label: 'Discrepancies', value: number.format(discrepancies) },
      ]}
    />
  )
}

function Details({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="rounded-2xl border border-slate-200 bg-white/80">
      <p className="border-b border-slate-200 px-4 py-3 text-sm font-semibold text-slate-900">
        {title}
      </p>
      <div className="overflow-x-auto">{children}</div>
    </div>
  )
}

function ReportExportButtons({ path, from, to }: { path: string; from: string; to: string }) {
  const [error, setError] = useState<string | null>(null)

  async function download(format: 'csv' | 'pdf') {
    setError(null)
    try {
      await downloadReport(path, { from: from || undefined, to: to || undefined, format })
    } catch {
      setError('Could not export the report.')
    }
  }

  return (
    <div className="flex flex-col items-end gap-1">
      <div className="flex gap-2">
        <button
          type="button"
          onClick={() => void download('csv')}
          className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
        >
          Export CSV
        </button>
        <button
          type="button"
          onClick={() => void download('pdf')}
          className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
        >
          Export PDF
        </button>
      </div>
      {error ? <p className="text-xs text-rose-700">{error}</p> : null}
    </div>
  )
}
