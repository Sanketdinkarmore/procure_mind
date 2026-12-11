export type AuditLogRow = {
  id: string
  actorUserId: string | null
  actorName: string
  action: string
  entityType: string
  entityId: string | null
  reason: string | null
  correlationId: string | null
  createdAtUtc: string
}

export type AuditLogListQuery = {
  search?: string
  entityType?: string
  action?: string
  actorUserId?: string
  entityId?: string
  from?: string
  to?: string
  page?: number
  pageSize?: number
}

export type AuditFilterOption = {
  entityType: string
  actions: string[]
}
