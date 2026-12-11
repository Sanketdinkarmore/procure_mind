export type QuotationStatus =
  | 'RECEIVED'
  | 'UNDER_EVALUATION'
  | 'SELECTED'
  | 'REJECTED'
  | 'WITHDRAWN'

export type QuotationItem = {
  id: string
  description: string
  quantity: number
  unitPrice: number
  taxRate: number
  discount: number
  lineTotal: number
  matchedPurchaseRequestItemId: string | null
}

export type QuotationSummary = {
  id: string
  rfqId: string
  vendorId: string
  vendorCode: string
  legalName: string
  quotationNumber: string | null
  quotationDate: string
  expiryDate: string | null
  currencyCode: string
  subtotal: number
  taxTotal: number
  discountTotal: number
  grandTotal: number
  deliveryDays: number | null
  warrantyMonths: number | null
  paymentTerms: string | null
  status: QuotationStatus
  createdAtUtc: string
}

export type Quotation = QuotationSummary & {
  items: QuotationItem[]
}

export type QuotationDocumentStatus = 'UPLOADED' | 'EXTRACTED' | 'FAILED'

export type QuotationExtractionStatus = 'PENDING' | 'PASSED' | 'NEEDS_REVIEW' | 'FAILED'

export type QuotationExtractionItem = {
  description: string
  quantity: number | null
  unitPrice: number | null
  taxRate: number | null
  discount: number | null
  lineTotal: number | null
  confidence: number | null
  evidence: string | null
}

export type QuotationExtractionDraft = {
  vendorName: string | null
  quotationNumber: string | null
  currencyCode: string | null
  quotationDate: string | null
  expiryDate: string | null
  items: QuotationExtractionItem[]
  deliveryDays: number | null
  warrantyMonths: number | null
  paymentTerms: string | null
  subtotal: number | null
  taxTotal: number | null
  discountTotal: number | null
  grandTotal: number | null
  warnings: string[]
  totalMismatches: string[]
}

export type QuotationExtraction = {
  id: string
  quotationDocumentId: string
  provider: string
  model: string
  promptVersion: string
  status: QuotationExtractionStatus
  errorMessage: string | null
  confidence: number | null
  inputTokens: number | null
  outputTokens: number | null
  processingDurationMs: number
  createdAtUtc: string
  data: QuotationExtractionDraft | null
}

export type QuotationDocument = {
  id: string
  quotationId: string
  originalFileName: string
  contentType: string
  fileSize: number
  status: QuotationDocumentStatus
  uploadedAtUtc: string
  latestExtraction: QuotationExtraction | null
}

export type ApplyQuotationExtractionRequest = {
  quotationNumber: string | null
  quotationDate: string | null
  expiryDate: string | null
  currencyCode: string | null
  deliveryDays: number | null
  warrantyMonths: number | null
  paymentTerms: string | null
  items: CreateQuotationItemRequest[]
}

export type CreateQuotationItemRequest = {
  description: string
  quantity: number
  unitPrice: number
  taxRate?: number
  discount?: number
  matchedPurchaseRequestItemId?: string | null
}

export type CreateQuotationRequest = {
  vendorId: string
  quotationNumber?: string | null
  quotationDate: string
  expiryDate?: string | null
  currencyCode?: string | null
  subtotal?: number | null
  taxTotal?: number | null
  discountTotal?: number | null
  grandTotal?: number | null
  deliveryDays?: number | null
  warrantyMonths?: number | null
  paymentTerms?: string | null
  items: CreateQuotationItemRequest[]
}