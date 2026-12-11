import { apiDownload, apiRequest, apiUpload } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import type { PagedResult } from '../../types/procurement'
import type {
  ApplyQuotationExtractionRequest,
  CreateQuotationRequest,
  Quotation,
  QuotationDocument,
  QuotationExtraction,
  QuotationSummary,
} from '../../types/quotations'

function token() {
  return getAccessToken()
}

export function listQuotationsByRfq(rfqId: string, page = 1, pageSize = 50) {
  const params = new URLSearchParams()
  params.set('page', String(page))
  params.set('pageSize', String(pageSize))
  return apiRequest<PagedResult<QuotationSummary>>(
    `/api/v1/rfqs/${rfqId}/quotations?${params.toString()}`,
    { token: token() },
  )
}

export function getQuotation(id: string) {
  return apiRequest<Quotation>(`/api/v1/quotations/${id}`, { token: token() })
}

export function createQuotation(rfqId: string, request: CreateQuotationRequest) {
  return apiRequest<Quotation>(`/api/v1/rfqs/${rfqId}/quotations`, {
    method: 'POST',
    body: request,
    token: token(),
  })
}

export function listQuotationDocuments(quotationId: string) {
  return apiRequest<QuotationDocument[]>(`/api/v1/quotations/${quotationId}/documents`, {
    token: token(),
  })
}

export function uploadQuotationDocument(quotationId: string, file: File) {
  const form = new FormData()
  form.append('file', file)
  return apiUpload<QuotationDocument>(
    `/api/v1/quotations/${quotationId}/documents`,
    form,
    token(),
  )
}

export function extractQuotationDocument(quotationId: string, documentId: string) {
  return apiRequest<QuotationExtraction>(
    `/api/v1/quotations/${quotationId}/documents/${documentId}/extract`,
    { method: 'POST', token: token() },
  )
}

export function applyQuotationExtraction(
  quotationId: string,
  documentId: string,
  request: ApplyQuotationExtractionRequest,
) {
  return apiRequest<void>(
    `/api/v1/quotations/${quotationId}/documents/${documentId}/apply`,
    { method: 'POST', body: request, token: token() },
  )
}

export async function downloadQuotationDocument(
  quotationId: string,
  documentId: string,
  fileName: string,
) {
  const blob = await apiDownload(
    `/api/v1/quotations/${quotationId}/documents/${documentId}/download`,
    token(),
  )
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = fileName
  anchor.click()
  URL.revokeObjectURL(url)
}