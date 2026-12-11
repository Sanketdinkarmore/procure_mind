import { apiRequest } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import type { PagedResult } from '../../types/procurement'
import type {
  AddRfqVendorRequest,
  CancelRfqRequest,
  CloseRfqRequest,
  CreateRfqRequest,
  RfqDetail,
  RfqListQuery,
  RfqSummary,
} from '../../types/rfqs'

function token() {
  return getAccessToken()
}

function buildQuery(q: RfqListQuery) {
  const params = new URLSearchParams()
  if (q.status) params.set('status', q.status)
  if (q.purchaseRequestId) params.set('purchaseRequestId', q.purchaseRequestId)
  params.set('page', String(q.page ?? 1))
  params.set('pageSize', String(q.pageSize ?? 20))
  if (q.sortBy) params.set('sortBy', q.sortBy)
  if (q.sortDescending) params.set('sortDescending', 'true')
  return params.toString()
}

export function listRfqs(q: RfqListQuery) {
  return apiRequest<PagedResult<RfqSummary>>(`/api/v1/rfqs?${buildQuery(q)}`, { token: token() })
}

export function getRfq(id: string) {
  return apiRequest<RfqDetail>(`/api/v1/rfqs/${id}`, { token: token() })
}

export function createRfq(input: CreateRfqRequest) {
  return apiRequest<RfqDetail>('/api/v1/rfqs', { method: 'POST', body: input, token: token() })
}

export function addRfqVendor(id: string, input: AddRfqVendorRequest) {
  return apiRequest<RfqDetail>(`/api/v1/rfqs/${id}/vendors`, {
    method: 'POST',
    body: input,
    token: token(),
  })
}

export function removeRfqVendor(id: string, vendorId: string) {
  return apiRequest<RfqDetail>(`/api/v1/rfqs/${id}/vendors/${vendorId}`, {
    method: 'DELETE',
    token: token(),
  })
}

export function issueRfq(id: string) {
  return apiRequest<RfqDetail>(`/api/v1/rfqs/${id}/issue`, { method: 'POST', token: token() })
}

export function closeRfq(id: string, input: CloseRfqRequest) {
  return apiRequest<RfqDetail>(`/api/v1/rfqs/${id}/close`, {
    method: 'POST',
    body: input,
    token: token(),
  })
}

export function cancelRfq(id: string, input: CancelRfqRequest) {
  return apiRequest<RfqDetail>(`/api/v1/rfqs/${id}/cancel`, {
    method: 'POST',
    body: input,
    token: token(),
  })
}

export function sendRfq(id: string) {
  return apiRequest<RfqDetail>(`/api/v1/rfqs/${id}/send`, { method: 'POST', token: token() })
}

export function retryRfqCommunication(id: string, communicationId: string) {
  return apiRequest<RfqDetail>(
    `/api/v1/rfqs/${id}/communications/${communicationId}/retry`,
    { method: 'POST', token: token() },
  )
}

export function getRfqPdfUrl(id: string) {
  return `/api/v1/rfqs/${id}/pdf`
}