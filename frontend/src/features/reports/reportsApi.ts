import { API_BASE, ApiError } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'

export type SpendingReportRow = {
  vendorId: string | null
  vendorName: string
  month: string
  purchaseOrderCount: number
  invoiceCount: number
  billedAmount: number
  totalAmount: number
  paidAmount: number
  outstandingAmount: number
}

export type SpendingReport = {
  rows: SpendingReportRow[]
  totalAmount: number
  totalBilled: number
  totalPaid: number
  totalOutstanding: number
}

export type VendorPerformanceRow = {
  vendorId: string
  vendorName: string
  purchaseOrderCount: number
  receiptCount: number
  onTimeReceiptRate: number
  averageInvoiceVariancePercent: number
  discrepancyCount: number
  matchedInvoiceCount: number
  invoiceCount: number
}

export type VendorPerformanceReport = {
  rows: VendorPerformanceRow[]
}

export type DiscrepancyReportRow = {
  invoiceId: string
  invoiceNumber: string
  vendorName: string
  type: string
  severity: string
  count: number
  resolvedCount: number
  createdAtUtc: string
}

export type DiscrepancyReport = {
  rows: DiscrepancyReportRow[]
  totalCount: number
  totalResolved: number
}

function query(params: Record<string, string | undefined>) {
  const search = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value) search.set(key, value)
  }
  const suffix = search.toString()
  return suffix ? `?${suffix}` : ''
}

export async function getSpendingReport(params: {
  from?: string
  to?: string
  vendorId?: string
}) {
  const response = await fetch(
    `${API_BASE}/api/v1/reports/spending${query(params)}`,
    { headers: { Authorization: `Bearer ${getAccessToken() ?? ''}` } },
  )
  if (!response.ok) throw new ApiError(response.status, await response.text())
  return (await response.json()) as SpendingReport
}

export async function getVendorPerformanceReport(params: { from?: string; to?: string }) {
  const response = await fetch(
    `${API_BASE}/api/v1/reports/vendors/performance${query(params)}`,
    { headers: { Authorization: `Bearer ${getAccessToken() ?? ''}` } },
  )
  if (!response.ok) throw new ApiError(response.status, await response.text())
  return (await response.json()) as VendorPerformanceReport
}

export async function getDiscrepancyReport(params: {
  from?: string
  to?: string
  vendorId?: string
}) {
  const response = await fetch(
    `${API_BASE}/api/v1/reports/discrepancies${query(params)}`,
    { headers: { Authorization: `Bearer ${getAccessToken() ?? ''}` } },
  )
  if (!response.ok) throw new ApiError(response.status, await response.text())
  return (await response.json()) as DiscrepancyReport
}

export async function downloadReport(path: string, params: Record<string, string | undefined>) {
  const response = await fetch(
    `${API_BASE}${path}${query({ ...params, format: params.format ?? 'csv' })}`,
    { headers: { Authorization: `Bearer ${getAccessToken() ?? ''}` } },
  )
  if (!response.ok) throw new ApiError(response.status, await response.text())
  const blob = await response.blob()
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = response.headers.get('content-disposition')?.split('filename=')[1]?.replace(/"/g, '') ?? 'report'
  document.body.appendChild(anchor)
  anchor.click()
  anchor.remove()
  URL.revokeObjectURL(url)
}