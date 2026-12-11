export type PaymentRow = {
  id: string
  invoiceId: string
  invoiceNumber: string | null
  vendorId: string
  vendorName: string
  purchaseOrderId: string | null
  poNumber: string | null
  paymentDate: string
  amount: number
  currencyCode: string
  paymentMethod: string
  paymentReference: string
  recordedByName: string
  createdAtUtc: string
}

export type PaymentListQuery = {
  search?: string
  page?: number
  pageSize?: number
}
