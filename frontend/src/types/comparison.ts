import type { QuotationStatus } from './quotations'
import type { RfqStatus } from './rfqs'

export type ComparisonItemCell = {
  quotationId: string
  quantity: number | null
  unitPrice: number | null
  lineTotal: number | null
  isMissing: boolean
  quantityMismatch: boolean
}

export type ComparisonItemRow = {
  rfqItemId: string
  description: string
  quantity: number
  unitOfMeasure: string
  targetUnitPrice: number
  cells: ComparisonItemCell[]
}

export type ComparisonQuotationColumn = {
  quotationId: string
  vendorId: string
  vendorCode: string
  vendorName: string
  currencyCode: string
  subtotal: number
  taxTotal: number
  discountTotal: number
  grandTotal: number
  calculatedItemTotal: number
  deliveryDays: number | null
  warrantyMonths: number | null
  paymentTerms: string | null
  expiryDate: string | null
  isExpired: boolean
  isComplete: boolean
  isComparable: boolean
  rank: number
  isCheapest: boolean
  missingInformation: string[]
  warnings: string[]
}

export type VendorSelection = {
  id: string
  rfqId: string
  selectedQuotationId: string
  selectedVendorId: string
  vendorName: string
  selectedByName: string
  decisionReason: string
  aiRecommendationId: string | null
  selectedAtUtc: string
  supersededAtUtc: string | null
}

export type AiRecommendationStatus = 'PENDING' | 'RUNNING' | 'SUCCEEDED' | 'FAILED'

export type AiRecommendationNote = {
  quotationId: string
  advantages: string[]
  disadvantages: string[]
  risks: string[]
}

export type AiRecommendationContent = {
  quotationId: string
  vendorId: string
  reason: string
  comparisons: AiRecommendationNote[]
  tradeoffs: string[]
  requiresHumanReview: boolean
}

export type AiRecommendation = {
  id: string
  rfqId: string
  status: AiRecommendationStatus
  provider: string | null
  model: string | null
  promptVersion: string
  errorMessage: string | null
  inputTokens: number | null
  outputTokens: number | null
  createdAtUtc: string
  completedAtUtc: string | null
  recommendation: AiRecommendationContent | null
}

export type RfqComparison = {
  rfqId: string
  rfqNumber: string
  status: RfqStatus
  currencyCode: string
  closingDate: string
  quotations: ComparisonQuotationColumn[]
  items: ComparisonItemRow[]
  missingInformation: string[]
  deterministicRecommendationQuotationId: string | null
  deterministicRecommendationBasis: string | null
  selection: VendorSelection | null
  latestRecommendation: AiRecommendation | null
}

export type SelectVendorInput = {
  quotationId: string
  decisionReason: string
  aiRecommendationId?: string | null
}

export type QuotationSelectionState = QuotationStatus
