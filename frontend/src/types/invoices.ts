export type InvoiceStatus =
  | 'UPLOADED'
  | 'PROCESSING'
  | 'NEEDS_REVIEW'
  | 'MATCHED'
  | 'DISCREPANCY'
  | 'PENDING_FINANCE_APPROVAL'
  | 'APPROVED_FOR_PAYMENT'
  | 'REJECTED'
  | 'PARTIALLY_PAID'
  | 'PAID'
  | 'CANCELLED'

export type InvoiceMatchingStatus = 'MATCHED' | 'DISCREPANCY'

export type InvoiceDiscrepancy = {
  id: string
  type: string
  expectedValue: string
  actualValue: string
  severity: 'LOW' | 'MEDIUM' | 'HIGH'
  explanation: string
  isResolved: boolean
  resolutionReason: string | null
  resolvedAtUtc: string | null
}

export type InvoiceMatchingResult = {
  id: string
  status: InvoiceMatchingStatus
  expectedSubtotal: number
  expectedTaxTotal: number
  expectedGrandTotal: number
  calculatedAtUtc: string
  calculatedByName: string
  discrepancies: InvoiceDiscrepancy[]
}

export type InvoiceApproval = {
  id: string
  decision: 'APPROVED' | 'REJECTED'
  approverName: string
  comments: string | null
  decidedAtUtc: string
}

export type InvoicePayment = {
  id: string
  paymentReference: string
  paymentDate: string
  amount: number
  currencyCode: string
  paymentMethod: string
  status: string
  recordedByName: string
  createdAtUtc: string
}

export type InvoiceSummary = {
  id: string
  invoiceNumber: string | null
  vendorId: string
  vendorName: string
  purchaseOrderId: string | null
  poNumber: string | null
  invoiceDate: string | null
  dueDate: string | null
  currencyCode: string
  grandTotal: number
  paidTotal: number
  status: InvoiceStatus
  isDuplicate: boolean
  createdAtUtc: string
}

export type InvoiceItem = {
  id: string
  purchaseOrderItemId: string | null
  description: string
  quantity: number
  unitPrice: number
  taxRate: number
  lineTotal: number
}

export type InvoiceDetail = {
  id: string
  invoiceNumber: string | null
  vendorId: string
  vendorName: string
  purchaseOrderId: string | null
  poNumber: string | null
  invoiceDate: string | null
  dueDate: string | null
  currencyCode: string
  subtotal: number
  taxTotal: number
  discountTotal: number
  grandTotal: number
  paidTotal: number
  remainingAmount: number
  status: InvoiceStatus
  isDuplicate: boolean
  notes: string | null
  originalFileName: string
  contentType: string
  fileSize: number
  extractedJson: string | null
  extractionProvider: string | null
  extractionModel: string | null
  extractionError: string | null
  extractionDurationMs: number | null
  uploadedByName: string
  approvedByName: string | null
  approvedAtUtc: string | null
  createdAtUtc: string
  items: InvoiceItem[]
  matchingResults: InvoiceMatchingResult[]
  approvals: InvoiceApproval[]
  payments: InvoicePayment[]
}

export type InvoiceListQuery = {
  search?: string
  status?: string
  vendorId?: string
  purchaseOrderId?: string
  page?: number
  pageSize?: number
}

export type InvoiceLineInput = {
  purchaseOrderItemId: string | null
  description: string
  quantity: number
  unitPrice: number
  taxRate: number
  lineTotal: number | null
}

export type UpdateInvoiceRequest = {
  purchaseOrderId: string | null
  invoiceNumber: string | null
  invoiceDate: string | null
  dueDate: string | null
  currencyCode: string
  subtotal: number
  taxTotal: number
  discountTotal: number
  grandTotal: number
  items: InvoiceLineInput[]
  notes: string | null
  reason: string
}
