import { apiRequest } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import type {
  ChangeVendorStatusRequest,
  VendorDetail,
  VendorFilters,
  VendorInput,
  VendorSummary,
} from '../../types/vendors'
import type { PagedResult } from '../../types/procurement'

function token() {
  return getAccessToken()
}

function buildQuery(filters: VendorFilters) {
  const params = new URLSearchParams()
  if (filters.search) params.set('search', filters.search)
  if (filters.status) params.set('status', filters.status)
  if (filters.category) params.set('category', filters.category)
  params.set('page', String(filters.page ?? 1))
  params.set('pageSize', String(filters.pageSize ?? 20))
  if (filters.sortBy) params.set('sortBy', filters.sortBy)
  if (filters.sortDescending) params.set('sortDescending', 'true')
  return params.toString()
}

export function listVendors(filters: VendorFilters) {
  return apiRequest<PagedResult<VendorSummary>>(`/api/v1/vendors?${buildQuery(filters)}`, {
    token: token(),
  })
}

export function getVendor(id: string) {
  return apiRequest<VendorDetail>(`/api/v1/vendors/${id}`, { token: token() })
}

export function createVendor(input: VendorInput) {
  return apiRequest<VendorDetail>('/api/v1/vendors', {
    method: 'POST',
    body: input,
    token: token(),
  })
}

export function updateVendor(id: string, input: VendorInput) {
  return apiRequest<VendorDetail>(`/api/v1/vendors/${id}`, {
    method: 'PUT',
    body: input,
    token: token(),
  })
}

export function changeVendorStatus(id: string, request: ChangeVendorStatusRequest) {
  return apiRequest<VendorDetail>(`/api/v1/vendors/${id}/status`, {
    method: 'PATCH',
    body: request,
    token: token(),
  })
}