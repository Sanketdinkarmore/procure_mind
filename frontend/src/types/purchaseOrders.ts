import type { RfqCommunicationMode, RfqCommunicationStatus } from './rfqs'

export type PurchaseOrderStatus =
  | 'DRAFT'
  | 'PENDING_APPROVAL'
  | 'APPROVED'
  | 'ISSUED'
  | 'PARTIALLY_RECEIVED'
  | 'FULLY_RECEIVED'
  | 'CLOSED'
  | 'CANCELLED'

export type PurchaseOrderItem = {
  id: string
  description: string
  unitOfMeasure: string
  quantity: number
  unitPrice: number
  taxRate: number
  discount: number
  lineTotal: number
  receivedQuantity: number
  remainingQuantity: number
}

export type PurchaseOrderRevision = {
  id: string
  revisionNumber: number
  reason: string
  changeSummary: string
  changedByName: string
  createdAtUtc: string
}

export type PurchaseOrderCommunication = {
  id: string
  mode: RfqCommunicationMode
  status: RfqCommunicationStatus
  recipient: string
  subject: string
  attemptCount: number
  lastError: string | null
  createdAtUtc: string
  sentAtUtc: string | null
}

export type GoodsReceiptLine = {
  id: string
  purchaseOrderItemId: string
  description: string
  orderedQuantity: number
  previouslyReceivedQuantity: number
  receivedQuantity: number
  damagedQuantity: number
  rejectedQuantity: number
  acceptedQuantity: number
}

export type GoodsReceipt = {
  id: string
  receiptNumber: string
  purchaseOrderId: string
  poNumber: string
  receivedDate: string
  receivedByName: string
  deliveryReference: string | null
  notes: string | null
  createdAtUtc: string
  lines: GoodsReceiptLine[]
}

export type PurchaseOrderSummary = {
  id: string
  poNumber: string
  rfqId: string
  rfqNumber: string
  vendorId: string
  vendorName: string
  currencyCode: string
  issueDate: string
  expectedDeliveryDate: string | null
  status: PurchaseOrderStatus
  grandTotal: number
  revisionNumber: number
  createdAtUtc: string
}

export type PurchaseOrderDetail = {
  id: string
  poNumber: string
  purchaseRequestId: string
  requestNumber: string
  requestTitle: string
  rfqId: string
  rfqNumber: string
  vendorId: string
  vendorCode: string
  vendorName: string
  vendorEmail: string
  vendorAddress: string | null
  vendorSelectionId: string
  quotationId: string
  issueDate: string
  expectedDeliveryDate: string | null
  currencyCode: string
  paymentTerms: string | null
  subtotal: number
  taxTotal: number
  discountTotal: number
  grandTotal: number
  termsAndConditions: string | null
  notes: string | null
  status: PurchaseOrderStatus
  revisionNumber: number
  createdByName: string
  approvedByName: string | null
  approvedAtUtc: string | null
  issuedAtUtc: string | null
  createdAtUtc: string
  items: PurchaseOrderItem[]
  revisions: PurchaseOrderRevision[]
  communications: PurchaseOrderCommunication[]
  receipts: GoodsReceipt[]
}

export type PurchaseOrderListQuery = {
  search?: string
  status?: string
  rfqId?: string
  page?: number
  pageSize?: number
}

export type CreatePurchaseOrderRequest = {
  rfqId: string
  expectedDeliveryDate: string | null
  paymentTerms: string | null
  termsAndConditions: string | null
  notes: string | null
}

export type AmendPurchaseOrderRequest = {
  reason: string
  expectedDeliveryDate: string | null
  paymentTerms: string | null
  termsAndConditions: string | null
  notes: string | null
}

export type GoodsReceiptListQuery = {
  search?: string
  purchaseOrderId?: string
  page?: number
  pageSize?: number
}

export type CreateGoodsReceiptRequest = {
  receivedDate: string | null
  deliveryReference: string | null
  notes: string | null
  lines: {
    purchaseOrderItemId: string
    receivedQuantity: number
    damagedQuantity: number
    rejectedQuantity: number
  }[]
}
