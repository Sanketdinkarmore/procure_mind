export type Notification = {
  id: string
  type: string
  title: string
  body: string
  relatedEntityType: string | null
  relatedEntityId: string | null
  isRead: boolean
  createdAtUtc: string
  readAtUtc: string | null
}

export type EmailMessage = {
  id: string
  toAddress: string
  toName: string | null
  subject: string
  mode: 'DEMO' | 'REAL'
  status: 'QUEUED' | 'SIMULATED' | 'SENT' | 'FAILED'
  relatedEntityType: string | null
  relatedEntityId: string | null
  providerMessageId: string | null
  attemptCount: number
  lastError: string | null
  createdAtUtc: string
  sentAtUtc: string | null
}

export type EmailMode = {
  mode: 'DEMO' | 'REAL'
  realDeliveryEnabled: boolean
}