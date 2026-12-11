export type RfqStatus =
  | 'DRAFT'
  | 'ISSUED'
  | 'RESPONSES_RECEIVED'
  | 'UNDER_EVALUATION'
  | 'CLOSED'
  | 'CANCELLED'

export type RfqCommunicationMode = 'DEMO' | 'EMAIL'

export type RfqCommunicationStatus = 'QUEUED' | 'SIMULATED' | 'SENT' | 'FAILED'

export type RfqItem = {
  id: string
  sourcePurchaseRequestItemId: string | null
  description: string
  quantity: number
  unitOfMeasure: string
  targetUnitPrice: number
  estimatedLineTotal: number
}

export type RfqVendor = {
  id: string
  vendorId: string
  vendorCode: string
  legalName: string
  email: string
  vendorStatus: string
  communicationStatus: RfqCommunicationStatus | null
  sentAtUtc: string | null
  responseReceivedAtUtc: string | null
}

export type RfqCommunication = {
  id: string
  rfqVendorId: string | null
  vendorName: string | null
  mode: RfqCommunicationMode
  status: RfqCommunicationStatus
  recipient: string
  subject: string
  attemptCount: number
  lastError: string | null
  createdAtUtc: string
  sentAtUtc: string | null
}

export type RfqDocument = {
  id: string
  contentType: string
  fileSize: number
  createdAtUtc: string
}

export type RfqSummary = {
  id: string
  rfqNumber: string
  purchaseRequestId: string
  requestNumber: string
  requestTitle: string
  currencyCode: string
  issueDate: string
  closingDate: string
  status: RfqStatus
  vendorCount: number
  estimatedValue: number
  createdAtUtc: string
  issuedAtUtc: string | null
}

export type RfqDetail = {
  id: string
  rfqNumber: string
  purchaseRequestId: string
  requestNumber: string
  requestTitle: string
  currencyCode: string
  description: string | null
  issueDate: string
  closingDate: string
  status: RfqStatus
  createdByName: string
  createdAtUtc: string
  issuedAtUtc: string | null
  items: RfqItem[]
  vendors: RfqVendor[]
  communications: RfqCommunication[]
  documents: RfqDocument[]
}

export type RfqListQuery = {
  status?: string
  purchaseRequestId?: string
  page?: number
  pageSize?: number
  sortBy?: string
  sortDescending?: boolean
}

export type CreateRfqRequest = {
  purchaseRequestId: string
  closingDate?: string | null
  description?: string | null
  vendorIds?: string[]
}

export type AddRfqVendorRequest = {
  vendorId: string
  allowInactive?: boolean
  reason?: string | null
}

export type CloseRfqRequest = { reason?: string | null }
export type CancelRfqRequest = { reason?: string | null }