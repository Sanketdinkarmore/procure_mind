import { apiRequest } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'

export type MyProfile = {
  id: string
  email: string
  firstName: string
  lastName: string
  departmentId: string | null
  departmentName: string | null
  roles: string[]
  notifyApprovalEmails: boolean
  notifyOverdueEmails: boolean
  notifyDailyDigest: boolean
}

export function getMyProfile() {
  return apiRequest<MyProfile>('/api/v1/profile', { token: getAccessToken() })
}

export function updateMyProfile(input: {
  firstName: string
  lastName: string
  notifyApprovalEmails: boolean
  notifyOverdueEmails: boolean
  notifyDailyDigest: boolean
}) {
  return apiRequest<MyProfile>('/api/v1/profile', {
    method: 'PUT',
    body: input,
    token: getAccessToken(),
  })
}

export function changeMyPassword(currentPassword: string, newPassword: string) {
  return apiRequest<void>('/api/v1/profile/change-password', {
    method: 'POST',
    body: { currentPassword, newPassword },
    token: getAccessToken(),
  })
}
