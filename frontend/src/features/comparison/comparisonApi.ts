import { apiRequest } from '../../lib/api'
import type {
  AiRecommendation,
  RfqComparison,
  SelectVendorInput,
  VendorSelection,
} from '../../types/comparison'

export function getComparison(rfqId: string) {
  return apiRequest<RfqComparison>(`/api/v1/rfqs/${rfqId}/comparison`)
}

export function requestAiRecommendation(rfqId: string) {
  return apiRequest<AiRecommendation>(`/api/v1/rfqs/${rfqId}/comparison/recommendation`, {
    method: 'POST',
  })
}

export function selectVendor(rfqId: string, input: SelectVendorInput) {
  return apiRequest<VendorSelection>(`/api/v1/rfqs/${rfqId}/select-vendor`, {
    method: 'POST',
    body: input,
  })
}

export function listSelections(rfqId: string) {
  return apiRequest<VendorSelection[]>(`/api/v1/rfqs/${rfqId}/selections`)
}
