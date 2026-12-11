export type VendorStatus = 'ACTIVE' | 'INACTIVE' | 'UNDER_REVIEW' | 'BLOCKED'

export type VendorSummary = {
  id: string
  vendorCode: string
  legalName: string
  contactPerson: string
  email: string
  category: string | null
  country: string
  status: VendorStatus
  createdAtUtc: string
  updatedAtUtc: string | null
}

export type VendorDetail = {
  id: string
  vendorCode: string
  legalName: string
  contactPerson: string
  email: string
  phone: string | null
  address: string | null
  country: string
  taxIdentifier: string | null
  paymentTerms: string | null
  category: string | null
  status: VendorStatus
  notes: string | null
  createdAtUtc: string
  updatedAtUtc: string | null
}

export type VendorInput = {
  vendorCode?: string | null
  legalName: string
  contactPerson: string
  email: string
  phone?: string | null
  address?: string | null
  country: string
  taxIdentifier?: string | null
  paymentTerms?: string | null
  category?: string | null
  status?: VendorStatus
  notes?: string | null
}

export type VendorFilters = {
  search?: string
  status?: string
  category?: string
  page?: number
  pageSize?: number
  sortBy?: string
  sortDescending?: boolean
}

export type ChangeVendorStatusRequest = {
  status: VendorStatus
  reason?: string | null
}