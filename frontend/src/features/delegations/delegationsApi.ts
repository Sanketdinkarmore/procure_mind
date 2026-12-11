import { apiRequest } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import type { ApprovalDelegation, DelegationCandidate } from '../../types/delegations'

export function listCandidates() {
  return apiRequest<DelegationCandidate[]>('/api/v1/delegations/candidates', {
    token: getAccessToken(),
  })
}

export function listMyDelegations() {
  return apiRequest<ApprovalDelegation[]>('/api/v1/delegations', { token: getAccessToken() })
}

export type CreateDelegationInput = {
  delegateUserId: string
  role: string | null
  startsOn: string
  endsOn: string
  reason: string | null
}

export function createDelegation(input: CreateDelegationInput) {
  return apiRequest<ApprovalDelegation>('/api/v1/delegations', {
    method: 'POST',
    body: input,
    token: getAccessToken(),
  })
}

export function updateDelegation(
  id: string,
  input: { startsOn: string; endsOn: string; isActive: boolean; reason: string | null },
) {
  return apiRequest<ApprovalDelegation>(`/api/v1/delegations/${id}`, {
    method: 'PUT',
    body: input,
    token: getAccessToken(),
  })
}

export function deleteDelegation(id: string) {
  return apiRequest<void>(`/api/v1/delegations/${id}`, {
    method: 'DELETE',
    token: getAccessToken(),
  })
}
