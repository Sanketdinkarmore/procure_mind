import { apiRequest } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import type { ApprovalRule, ApprovalRuleInput } from '../../types/approvalRules'

function token() {
  return getAccessToken()
}

export function listApprovalRules() {
  return apiRequest<ApprovalRule[]>('/api/v1/approval-rules', { token: token() })
}

export function createApprovalRule(input: ApprovalRuleInput) {
  return apiRequest<ApprovalRule>('/api/v1/approval-rules', {
    method: 'POST',
    body: input,
    token: token(),
  })
}

export function updateApprovalRule(id: string, input: ApprovalRuleInput) {
  return apiRequest<ApprovalRule>(`/api/v1/approval-rules/${id}`, {
    method: 'PUT',
    body: input,
    token: token(),
  })
}
