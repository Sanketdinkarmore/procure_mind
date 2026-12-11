import { apiDownload, apiRequest } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'

export type VendorScorecardTrendRow = {
  vendorId: string
  vendorName: string
  month: string
  purchaseOrderCount: number
  receiptCount: number
  onTimeReceiptRate: number
  averageInvoiceVariancePercent: number
  discrepancyCount: number
}

export type VendorScorecardTrends = { rows: VendorScorecardTrendRow[] }

type TrendFilters = { from?: string; to?: string; vendorId?: string }

function buildQuery(filters: TrendFilters) {
  const params = new URLSearchParams()
  if (filters.from) params.set('from', filters.from)
  if (filters.to) params.set('to', filters.to)
  if (filters.vendorId) params.set('vendorId', filters.vendorId)
  return params.toString()
}

export function getVendorScorecardTrends(filters: TrendFilters) {
  const query = buildQuery(filters)
  return apiRequest<VendorScorecardTrends>(
    `/api/v1/reports/vendors/scorecard-trends${query ? `?${query}` : ''}`,
    { token: getAccessToken() },
  )
}

export async function downloadVendorScorecardTrends(filters: TrendFilters) {
  const params = new URLSearchParams(buildQuery(filters))
  params.set('format', 'csv')
  const blob = await apiDownload(
    `/api/v1/reports/vendors/scorecard-trends/export?${params.toString()}`,
    getAccessToken(),
  )
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = 'vendor-scorecard-trends.csv'
  document.body.appendChild(link)
  link.click()
  link.remove()
  window.setTimeout(() => URL.revokeObjectURL(url), 1000)
}
