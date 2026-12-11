import { API_BASE, apiRequest } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import type { PagedResult } from '../../types/procurement'
import type {
  AmendPurchaseOrderRequest,
  CreateGoodsReceiptRequest,
  CreatePurchaseOrderRequest,
  GoodsReceipt,
  GoodsReceiptListQuery,
  PurchaseOrderDetail,
  PurchaseOrderListQuery,
  PurchaseOrderSummary,
} from '../../types/purchaseOrders'

function token() {
  return getAccessToken()
}

function buildQuery(q: PurchaseOrderListQuery) {
  const params = new URLSearchParams()
  if (q.search) params.set('search', q.search)
  if (q.status) params.set('status', q.status)
  if (q.rfqId) params.set('rfqId', q.rfqId)
  params.set('page', String(q.page ?? 1))
  params.set('pageSize', String(q.pageSize ?? 20))
  return params.toString()
}

export function listPurchaseOrders(q: PurchaseOrderListQuery) {
  return apiRequest<PagedResult<PurchaseOrderSummary>>(
    `/api/v1/purchase-orders?${buildQuery(q)}`,
    { token: token() },
  )
}

export function getPurchaseOrder(id: string) {
  return apiRequest<PurchaseOrderDetail>(`/api/v1/purchase-orders/${id}`, { token: token() })
}

export function createPurchaseOrder(input: CreatePurchaseOrderRequest) {
  return apiRequest<PurchaseOrderDetail>('/api/v1/purchase-orders', {
    method: 'POST',
    body: input,
    token: token(),
  })
}

export function submitPurchaseOrder(id: string) {
  return apiRequest<PurchaseOrderDetail>(`/api/v1/purchase-orders/${id}/submit`, {
    method: 'POST',
    token: token(),
  })
}

export function approvePurchaseOrder(id: string, note: string | null) {
  return apiRequest<PurchaseOrderDetail>(`/api/v1/purchase-orders/${id}/approve`, {
    method: 'POST',
    body: { note },
    token: token(),
  })
}

export function issuePurchaseOrder(id: string) {
  return apiRequest<PurchaseOrderDetail>(`/api/v1/purchase-orders/${id}/issue`, {
    method: 'POST',
    token: token(),
  })
}

export function amendPurchaseOrder(id: string, input: AmendPurchaseOrderRequest) {
  return apiRequest<PurchaseOrderDetail>(`/api/v1/purchase-orders/${id}/amend`, {
    method: 'POST',
    body: input,
    token: token(),
  })
}

export function cancelPurchaseOrder(id: string, reason: string | null) {
  return apiRequest<PurchaseOrderDetail>(`/api/v1/purchase-orders/${id}/cancel`, {
    method: 'POST',
    body: { reason },
    token: token(),
  })
}

export function closePurchaseOrder(id: string, note: string | null) {
  return apiRequest<PurchaseOrderDetail>(`/api/v1/purchase-orders/${id}/close`, {
    method: 'POST',
    body: { note },
    token: token(),
  })
}

export function sendPurchaseOrder(id: string) {
  return apiRequest<PurchaseOrderDetail>(`/api/v1/purchase-orders/${id}/send`, {
    method: 'POST',
    token: token(),
  })
}

export function retryPurchaseOrderCommunication(id: string, communicationId: string) {
  return apiRequest<PurchaseOrderDetail>(
    `/api/v1/purchase-orders/${id}/communications/${communicationId}/retry`,
    { method: 'POST', token: token() },
  )
}

export function listGoodsReceipts(query: GoodsReceiptListQuery) {
  const params = new URLSearchParams()
  if (query.search) params.set('search', query.search)
  if (query.purchaseOrderId) params.set('purchaseOrderId', query.purchaseOrderId)
  params.set('page', String(query.page ?? 1))
  params.set('pageSize', String(query.pageSize ?? 20))

  return apiRequest<PagedResult<GoodsReceipt>>(
    `/api/v1/goods-receipts?${params.toString()}`,
    { token: token() },
  )
}

export function createGoodsReceipt(id: string, input: CreateGoodsReceiptRequest) {
  return apiRequest<GoodsReceipt>(`/api/v1/purchase-orders/${id}/receipts`, {
    method: 'POST',
    body: input,
    token: token(),
  })
}

export async function downloadPurchaseOrderPdf(id: string, poNumber: string, revision: number) {
  const accessToken = token()
  const response = await fetch(`${API_BASE}/api/v1/purchase-orders/${id}/pdf`, {
    headers: accessToken ? { Authorization: `Bearer ${accessToken}` } : {},
  })

  if (!response.ok) {
    window.alert('Could not download the purchase order PDF.')
    return
  }

  const blob = await response.blob()
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = `${poNumber}-rev${revision}.pdf`
  link.click()
  URL.revokeObjectURL(url)
}
