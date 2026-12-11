import { apiRequest } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import type { InvoiceAgingSummary, OverdueReminderResult } from '../../types/aging'

export function getInvoiceAging(asOf?: string, vendorId?: string) {
  const params = new URLSearchParams()
  if (asOf) params.set('asOf', asOf)
  if (vendorId) params.set('vendorId', vendorId)
  const query = params.toString()

  return apiRequest<InvoiceAgingSummary>(
    `/api/v1/invoices/aging${query ? `?${query}` : ''}`,
    { token: getAccessToken() },
  )
}

export function sendOverdueReminders() {
  return apiRequest<OverdueReminderResult>('/api/v1/invoices/overdue-reminders', {
    method: 'POST',
    token: getAccessToken(),
  })
}
