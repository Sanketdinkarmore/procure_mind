import { getAccessToken } from '../../lib/authStorage'
import { apiRequest } from '../../lib/api'
import type { PagedResult } from '../../types/procurement'
import type { PaymentListQuery, PaymentRow } from '../../types/payments'

function token() {
  return getAccessToken()
}

export function listPayments(query: PaymentListQuery) {
  const params = new URLSearchParams()
  if (query.search) params.set('search', query.search)
  params.set('page', String(query.page ?? 1))
  params.set('pageSize', String(query.pageSize ?? 20))

  return apiRequest<PagedResult<PaymentRow>>(`/api/v1/payments?${params.toString()}`, {
    token: token(),
  })
}
