export type PurchaseRequestStatus =
  | 'DRAFT'
  | 'SUBMITTED'
  | 'PENDING_APPROVAL'
  | 'CHANGES_REQUESTED'
  | 'APPROVED'
  | 'REJECTED'
  | 'CANCELLED'
  | 'IN_SOURCING'
  | 'COMPLETED'

export type PurchaseRequestPriority = 'LOW' | 'NORMAL' | 'HIGH' | 'URGENT'

export type PurchaseRequestItem = {
  id: string
  itemName: string
  description: string | null
  quantity: number
  unitOfMeasure: string
  estimatedUnitPrice: number
  estimatedLineTotal: number
  specificationsJson: string | null
}

export type StatusHistoryEntry = {
  fromStatus: PurchaseRequestStatus | null
  toStatus: PurchaseRequestStatus
  changedByName: string
  comment: string | null
  changedAtUtc: string
}

export type PurchaseRequestSummary = {
  id: string
  requestNumber: string
  title: string
  requesterId: string
  requesterName: string
  departmentId: string
  departmentName: string
  currencyCode: string
  estimatedTotal: number
  priority: PurchaseRequestPriority
  status: PurchaseRequestStatus
  requestedDeliveryDate: string
  createdAtUtc: string
  submittedAtUtc: string | null
}

export type PurchaseRequestDetail = {
  id: string
  requestNumber: string
  title: string
  description: string | null
  businessJustification: string
  requesterId: string
  requesterName: string
  departmentId: string
  departmentName: string
  currencyCode: string
  estimatedTotal: number
  priority: PurchaseRequestPriority
  status: PurchaseRequestStatus
  requestedDeliveryDate: string
  createdAtUtc: string
  submittedAtUtc: string | null
  items: PurchaseRequestItem[]
  statusHistory: StatusHistoryEntry[]
}

export type PagedResult<T> = {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export type PurchaseRequestItemInput = {
  itemName: string
  description: string | null
  quantity: number
  unitOfMeasure: string
  estimatedUnitPrice: number
  specificationsJson: string | null
}

export type PurchaseRequestInput = {
  title: string
  description: string | null
  businessJustification: string
  departmentId?: string | null
  priority: PurchaseRequestPriority
  currencyCode: string
  requestedDeliveryDate: string
  items: PurchaseRequestItemInput[]
}

export type ApprovalStep = {
  stepNumber: number
  requiredRole: string
  maximumApproverAmount: number | null
  status: string
  decidedByName: string | null
  comments: string | null
  decidedAtUtc: string | null
}

export type ApprovalTimeline = {
  instanceId: string
  status: string
  currentStep: number
  createdAtUtc: string
  completedAtUtc: string | null
  steps: ApprovalStep[]
}

export type ApprovalDecision = 'Approved' | 'Rejected' | 'ChangesRequested'

export type PurchaseRequestFilters = {
  status?: string
  search?: string
  awaitingMyAction?: boolean
  page?: number
  pageSize?: number
}
