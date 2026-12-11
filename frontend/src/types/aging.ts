export type InvoiceAgingRow = {
  invoiceId: string
  invoiceNumber: string | null
  vendorName: string
  poNumber: string | null
  dueDate: string | null
  daysOverdue: number
  bucket: string
  outstandingAmount: number
  currencyCode: string
  status: string
}

/** Totals are per currency: amounts in different currencies are never combined. */
export type InvoiceAgingCurrencySummary = {
  currencyCode: string
  bucketTotals: Record<string, number>
  totalOutstanding: number
  totalOverdue: number
  overdueCount: number
}

export type InvoiceAgingSummary = {
  asOf: string
  rows: InvoiceAgingRow[]
  currencies: InvoiceAgingCurrencySummary[]
}

export type OverdueReminderResult = {
  sent: number
  skipped: number
  failed: number
  overdueByCurrency: Record<string, number>
}
