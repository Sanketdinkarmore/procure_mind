import { apiRequest } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import type { PagedResult } from '../../types/procurement'
import type { EmailMessage, EmailMode, Notification } from '../../types/notifications'

function token() {
  return getAccessToken()
}

export function getUnreadCount(accessToken: string | null = token()) {
  return apiRequest<{ count: number }>('/api/v1/notifications/unread-count', {
    token: accessToken,
  })
}

export function listNotifications(unreadOnly = false, page = 1, pageSize = 20) {
  const params = new URLSearchParams()
  if (unreadOnly) params.set('unreadOnly', 'true')
  params.set('page', String(page))
  params.set('pageSize', String(pageSize))
  return apiRequest<PagedResult<Notification>>(`/api/v1/notifications?${params.toString()}`, {
    token: token(),
  })
}

export function markNotificationRead(id: string) {
  return apiRequest<void>(`/api/v1/notifications/${id}/read`, { method: 'POST', token: token() })
}

export function markAllNotificationsRead() {
  return apiRequest<void>('/api/v1/notifications/read-all', { method: 'POST', token: token() })
}

export function getEmailMode() {
  return apiRequest<EmailMode>('/api/v1/notifications/email-mode', { token: token() })
}

export function listOutbox(page = 1, pageSize = 20) {
  const params = new URLSearchParams()
  params.set('page', String(page))
  params.set('pageSize', String(pageSize))
  return apiRequest<PagedResult<EmailMessage>>(`/api/v1/notifications/outbox?${params.toString()}`, {
    token: token(),
  })
}