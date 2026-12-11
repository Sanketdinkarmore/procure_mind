import { apiRequest } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import type {
  ApprovalDecision,
  ApprovalTimeline,
  PagedResult,
  PurchaseRequestDetail,
  PurchaseRequestFilters,
  PurchaseRequestInput,
  PurchaseRequestSummary,
} from '../../types/procurement'

function token() {
  return getAccessToken()
}

function buildQuery(filters: PurchaseRequestFilters) {
  const params = new URLSearchParams()
  if (filters.status) params.set('status', filters.status)
  if (filters.search) params.set('search', filters.search)
  if (filters.awaitingMyAction) params.set('awaitingMyAction', 'true')
  params.set('page', String(filters.page ?? 1))
  params.set('pageSize', String(filters.pageSize ?? 20))
  params.set('sortDescending', 'true')
  return params.toString()
}

export function listPurchaseRequests(filters: PurchaseRequestFilters) {
  return apiRequest<PagedResult<PurchaseRequestSummary>>(
    `/api/v1/purchase-requests?${buildQuery(filters)}`,
    { token: token() },
  )
}

export function getPurchaseRequest(id: string) {
  return apiRequest<PurchaseRequestDetail>(`/api/v1/purchase-requests/${id}`, {
    token: token(),
  })
}

export function createPurchaseRequest(input: PurchaseRequestInput) {
  return apiRequest<PurchaseRequestDetail>('/api/v1/purchase-requests', {
    method: 'POST',
    body: input,
    token: token(),
  })
}

export function updatePurchaseRequest(id: string, input: PurchaseRequestInput) {
  return apiRequest<PurchaseRequestDetail>(`/api/v1/purchase-requests/${id}`, {
    method: 'PUT',
    body: input,
    token: token(),
  })
}

export function submitPurchaseRequest(id: string) {
  return apiRequest<PurchaseRequestDetail>(`/api/v1/purchase-requests/${id}/submit`, {
    method: 'POST',
    token: token(),
  })
}

export function cancelPurchaseRequest(id: string, reason: string) {
  return apiRequest<PurchaseRequestDetail>(`/api/v1/purchase-requests/${id}/cancel`, {
    method: 'POST',
    body: { reason: reason.trim() || null },
    token: token(),
  })
}

export function getApprovalTimeline(id: string) {
  return apiRequest<ApprovalTimeline>(`/api/v1/purchase-requests/${id}/approvals`, {
    token: token(),
  })
}

export function decidePurchaseRequest(
  id: string,
  decision: ApprovalDecision,
  comments: string,
) {
  return apiRequest<PurchaseRequestDetail>(
    `/api/v1/purchase-requests/${id}/approvals/decision`,
    {
      method: 'POST',
      body: { decision, comments: comments.trim() || null },
      token: token(),
    },
  )
}
