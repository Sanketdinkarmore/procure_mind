import { apiDownload, apiRequest, apiUpload } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import type { PagedResult } from '../../types/procurement'
import type {
  InvoiceDetail,
  InvoiceListQuery,
  InvoiceSummary,
  UpdateInvoiceRequest,
} from '../../types/invoices'

function token() {
  return getAccessToken()
}

function buildQuery(query: InvoiceListQuery) {
  const params = new URLSearchParams()
  if (query.search) params.set('search', query.search)
  if (query.status) params.set('status', query.status)
  if (query.vendorId) params.set('vendorId', query.vendorId)
  if (query.purchaseOrderId) params.set('purchaseOrderId', query.purchaseOrderId)
  params.set('page', String(query.page ?? 1))
  params.set('pageSize', String(query.pageSize ?? 20))
  return params.toString()
}

export function listInvoices(query: InvoiceListQuery) {
  return apiRequest<PagedResult<InvoiceSummary>>(`/api/v1/invoices?${buildQuery(query)}`, {
    token: token(),
  })
}

export function getInvoice(id: string) {
  return apiRequest<InvoiceDetail>(`/api/v1/invoices/${id}`, { token: token() })
}

export function uploadInvoice(input: {
  vendorId: string
  purchaseOrderId: string | null
  invoiceNumber: string
  invoiceDate: string
  dueDate: string
  currencyCode: string
  notes: string
  file: File
}) {
  const form = new FormData()
  form.set('vendorId', input.vendorId)
  if (input.purchaseOrderId) form.set('purchaseOrderId', input.purchaseOrderId)
  if (input.invoiceNumber) form.set('invoiceNumber', input.invoiceNumber)
  if (input.invoiceDate) form.set('invoiceDate', input.invoiceDate)
  if (input.dueDate) form.set('dueDate', input.dueDate)
  if (input.currencyCode) form.set('currencyCode', input.currencyCode)
  if (input.notes) form.set('notes', input.notes)
  form.set('file', input.file)
  return apiUpload<InvoiceDetail>('/api/v1/invoices', form, token())
}

export function extractInvoice(id: string) {
  return apiRequest<InvoiceDetail>(`/api/v1/invoices/${id}/extract`, {
    method: 'POST',
    token: token(),
  })
}

export function updateInvoice(id: string, input: UpdateInvoiceRequest) {
  return apiRequest<InvoiceDetail>(`/api/v1/invoices/${id}/extracted-data`, {
    method: 'PUT',
    body: input,
    token: token(),
  })
}

export function matchInvoice(id: string) {
  return apiRequest<InvoiceDetail>(`/api/v1/invoices/${id}/match`, {
    method: 'POST',
    token: token(),
  })
}

export function resolveDiscrepancy(id: string, discrepancyId: string, reason: string) {
  return apiRequest<InvoiceDetail>(
    `/api/v1/invoices/${id}/discrepancies/${discrepancyId}/resolve`,
    { method: 'POST', body: { reason }, token: token() },
  )
}

export function approveInvoice(id: string, comments: string | null) {
  return apiRequest<InvoiceDetail>(`/api/v1/invoices/${id}/approve`, {
    method: 'POST',
    body: { comments },
    token: token(),
  })
}

export function rejectInvoice(id: string, reason: string) {
  return apiRequest<InvoiceDetail>(`/api/v1/invoices/${id}/reject`, {
    method: 'POST',
    body: { reason },
    token: token(),
  })
}

export function recordInvoicePayment(
  id: string,
  input: { paymentReference: string; paymentDate: string; amount: number; paymentMethod: string },
) {
  return apiRequest<InvoiceDetail>(`/api/v1/invoices/${id}/payments`, {
    method: 'POST',
    body: input,
    token: token(),
  })
}

export async function downloadInvoiceDocument(invoice: InvoiceDetail) {
  const blob = await apiDownload(`/api/v1/invoices/${invoice.id}/document`, token())
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = invoice.originalFileName
  document.body.appendChild(link)
  link.click()
  link.remove()
  window.setTimeout(() => URL.revokeObjectURL(url), 1000)
}
