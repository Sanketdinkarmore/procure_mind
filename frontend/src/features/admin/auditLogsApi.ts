import { apiDownload, apiRequest } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import type { PagedResult } from '../../types/procurement'
import type { AuditFilterOption, AuditLogListQuery, AuditLogRow } from '../../types/audit'

function token() {
  return getAccessToken()
}

function buildQuery(query: AuditLogListQuery) {
  const params = new URLSearchParams()
  if (query.search) params.set('search', query.search)
  if (query.entityType) params.set('entityType', query.entityType)
  if (query.action) params.set('action', query.action)
  if (query.actorUserId) params.set('actorUserId', query.actorUserId)
  if (query.entityId) params.set('entityId', query.entityId)
  if (query.from) params.set('from', query.from)
  if (query.to) params.set('to', query.to)
  params.set('page', String(query.page ?? 1))
  params.set('pageSize', String(query.pageSize ?? 50))
  return params.toString()
}

export function listAuditLogs(query: AuditLogListQuery) {
  return apiRequest<PagedResult<AuditLogRow>>(`/api/v1/audit-logs?${buildQuery(query)}`, {
    token: token(),
  })
}

export function getAuditFilterOptions() {
  return apiRequest<AuditFilterOption[]>('/api/v1/audit-logs/filters', { token: token() })
}

export async function downloadAuditLogs(query: AuditLogListQuery) {
  const blob = await apiDownload(`/api/v1/audit-logs/export?${buildQuery(query)}`, token())
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = 'audit-log.csv'
  document.body.appendChild(link)
  link.click()
  link.remove()
  window.setTimeout(() => URL.revokeObjectURL(url), 1000)
}
