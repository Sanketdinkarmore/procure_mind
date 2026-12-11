import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useParams } from 'react-router-dom'
import { API_BASE, ApiError } from '../../lib/api'
import { formatDate, formatMoney } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { StatusBadge } from '../../components/StatusBadge'
import {
  addRfqVendor,
  cancelRfq,
  closeRfq,
  getRfq,
  issueRfq,
  removeRfqVendor,
  retryRfqCommunication,
  sendRfq,
} from './rfqsApi'
import { listQuotationsByRfq } from '../quotations/quotationsApi'
import type { RfqVendor } from '../../types/rfqs'
import { listVendors } from '../vendors/vendorsApi'
import { useAuth } from '../auth/AuthContext'
import { MANAGE_ROLES, hasAnyRole } from '../../lib/roles'

export function RfqDetailPage() {
  const { id } = useParams<{ id: string }>()
  const { user } = useAuth()
  const canManage = hasAnyRole(user?.roles, MANAGE_ROLES)
  const queryClient = useQueryClient()
  const [actionError, setActionError] = useState<string | null>(null)
  const [vendorToAdd, setVendorToAdd] = useState('')

  const query = useQuery({
    queryKey: ['rfq', id],
    queryFn: () => getRfq(id!),
    enabled: Boolean(id),
  })

  const vendorsQuery = useQuery({
    queryKey: ['vendors-all'],
    queryFn: () => listVendors({ page: 1, pageSize: 100 }),
  })

  const quotationsQuery = useQuery({
    queryKey: ['quotations', id],
    queryFn: () => listQuotationsByRfq(id!),
    enabled: Boolean(id),
  })

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: ['rfq', id] })
    void queryClient.invalidateQueries({ queryKey: ['rfqs'] })
  }

  const issueMutation = useMutation({
    mutationFn: () => issueRfq(id!),
    onSuccess: invalidate,
    onError: (error) =>
      setActionError(error instanceof ApiError ? error.message : 'Could not issue RFQ.'),
  })
  const sendMutation = useMutation({
    mutationFn: () => sendRfq(id!),
    onSuccess: invalidate,
    onError: (error) =>
      setActionError(error instanceof ApiError ? error.message : 'Could not send RFQ.'),
  })
  const closeMutation = useMutation({
    mutationFn: () => closeRfq(id!, { reason: null }),
    onSuccess: invalidate,
    onError: (error) =>
      setActionError(error instanceof ApiError ? error.message : 'Could not close RFQ.'),
  })
  const cancelMutation = useMutation({
    mutationFn: () => cancelRfq(id!, { reason: null }),
    onSuccess: invalidate,
    onError: (error) =>
      setActionError(error instanceof ApiError ? error.message : 'Could not cancel RFQ.'),
  })
  const addVendorMutation = useMutation({
    mutationFn: (vendorId: string) => addRfqVendor(id!, { vendorId }),
    onSuccess: () => {
      setVendorToAdd('')
      invalidate()
    },
    onError: (error) =>
      setActionError(error instanceof ApiError ? error.message : 'Could not add vendor.'),
  })
  const removeVendorMutation = useMutation({
    mutationFn: (vendorId: string) => removeRfqVendor(id!, vendorId),
    onSuccess: invalidate,
    onError: (error) =>
      setActionError(error instanceof ApiError ? error.message : 'Could not remove vendor.'),
  })
  const retryMutation = useMutation({
    mutationFn: (communicationId: string) => retryRfqCommunication(id!, communicationId),
    onSuccess: invalidate,
    onError: (error) =>
      setActionError(error instanceof ApiError ? error.message : 'Could not retry.'),
  })

  if (query.isPending) return <LoadingBlock label="Loading RFQ…" />
  if (query.isError)
    return (
      <ErrorState
        message={query.error instanceof ApiError ? query.error.message : 'Could not load RFQ.'}
      />
    )
  if (!query.data) return null

  const rfq = query.data
  const isDraft = rfq.status === 'DRAFT'
  const isIssued =
    rfq.status === 'ISSUED' ||
    rfq.status === 'RESPONSES_RECEIVED' ||
    rfq.status === 'UNDER_EVALUATION'

  const availableVendors = (vendorsQuery.data?.items ?? []).filter(
    (vendor) => !rfq.vendors.some((item) => item.vendorId === vendor.id),
  )

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <Link to="/rfqs" className="text-sm text-sky-700 hover:underline">
            ← Back to RFQs
          </Link>
          <h1 className="mt-1 text-3xl font-semibold text-slate-900">{rfq.rfqNumber}</h1>
          <p className="mt-1 text-sm text-slate-600">
            {rfq.requestTitle} · {rfq.requestNumber}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <StatusBadge status={rfq.status} />
          {isDraft && canManage ? (
            <>
              <button
                type="button"
                onClick={() => issueMutation.mutate()}
                disabled={issueMutation.isPending || rfq.vendors.length === 0}
                className="rounded-lg bg-sky-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-50"
              >
                {issueMutation.isPending ? 'Issuing…' : 'Issue'}
              </button>
              <button
                type="button"
                onClick={() => cancelMutation.mutate()}
                className="rounded-lg border border-rose-300 px-3 py-1.5 text-sm font-medium text-rose-700 hover:bg-rose-50"
              >
                Cancel
              </button>
            </>
          ) : null}
          {isIssued && canManage ? (
            <>
              <button
                type="button"
                onClick={() => sendMutation.mutate()}
                disabled={sendMutation.isPending}
                className="rounded-lg bg-sky-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-50"
              >
                {sendMutation.isPending ? 'Sending…' : 'Send to vendors'}
              </button>
              <button
                type="button"
                onClick={() => closeMutation.mutate()}
                className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
              >
                Close
              </button>
              <button
                type="button"
                onClick={() => cancelMutation.mutate()}
                className="rounded-lg border border-rose-300 px-3 py-1.5 text-sm font-medium text-rose-700 hover:bg-rose-50"
              >
                Cancel
              </button>
            </>
          ) : null}
          <a
            href={`/api/v1/rfqs/${rfq.id}/pdf`}
            target="_blank"
            rel="noreferrer"
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
            onClick={(event) => {
              // attach token via fetch? fallback: open in new tab (auth cookie not used). Use download link with token param not supported. Instead fetch blob.
              event.preventDefault()
              void downloadPdf(rfq.id, rfq.rfqNumber)
            }}
          >
            Download PDF
          </a>
        </div>
      </div>

      {actionError ? <ErrorState message={actionError} /> : null}

      <div className="grid gap-4 sm:grid-cols-3">
        <div className="rounded-2xl border border-slate-200 bg-white/80 p-4">
          <p className="text-xs uppercase tracking-wide text-slate-500">Currency</p>
          <p className="mt-1 text-lg font-semibold text-slate-900">{rfq.currencyCode}</p>
        </div>
        <div className="rounded-2xl border border-slate-200 bg-white/80 p-4">
          <p className="text-xs uppercase tracking-wide text-slate-500">Closing date</p>
          <p className="mt-1 text-lg font-semibold text-slate-900">
            {formatDate(rfq.closingDate)}
          </p>
        </div>
        <div className="rounded-2xl border border-slate-200 bg-white/80 p-4">
          <p className="text-xs uppercase tracking-wide text-slate-500">Issued</p>
          <p className="mt-1 text-lg font-semibold text-slate-900">
            {rfq.issuedAtUtc ? formatDate(rfq.issuedAtUtc) : '—'}
          </p>
        </div>
      </div>

      {rfq.description ? (
        <p className="text-sm text-slate-700">{rfq.description}</p>
      ) : null}

      <section className="space-y-3">
        <h2 className="text-xl font-semibold text-slate-900">Items</h2>
        <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
          <table className="min-w-full divide-y divide-slate-200 text-sm">
            <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
              <tr>
                <th className="px-4 py-3">Description</th>
                <th className="px-4 py-3">Qty</th>
                <th className="px-4 py-3">Unit</th>
                <th className="px-4 py-3 text-right">Target price</th>
                <th className="px-4 py-3 text-right">Est. total</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {rfq.items.map((item) => (
                <tr key={item.id}>
                  <td className="px-4 py-3 text-slate-900">{item.description}</td>
                  <td className="px-4 py-3 text-slate-700">{item.quantity}</td>
                  <td className="px-4 py-3 text-slate-700">{item.unitOfMeasure}</td>
                  <td className="px-4 py-3 text-right text-slate-700">
                    {formatMoney(item.targetUnitPrice, rfq.currencyCode)}
                  </td>
                  <td className="px-4 py-3 text-right font-medium text-slate-900">
                    {formatMoney(item.estimatedLineTotal, rfq.currencyCode)}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>

      <section className="space-y-3">
        <div className="flex flex-wrap items-end justify-between gap-3">
          <h2 className="text-xl font-semibold text-slate-900">Invited vendors</h2>
          {isDraft && canManage ? (
            <div className="flex gap-2">
              <select
                className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm"
                value={vendorToAdd}
                onChange={(event) => setVendorToAdd(event.target.value)}
              >
                <option value="">Add vendor…</option>
                {availableVendors.map((vendor) => (
                  <option key={vendor.id} value={vendor.id}>
                    {vendor.legalName} ({vendor.vendorCode})
                  </option>
                ))}
              </select>
              <button
                type="button"
                disabled={!vendorToAdd || addVendorMutation.isPending}
                onClick={() => vendorToAdd && addVendorMutation.mutate(vendorToAdd)}
                className="rounded-lg bg-sky-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-50"
              >
                Add
              </button>
            </div>
          ) : null}
        </div>
        {rfq.vendors.length === 0 ? (
          <EmptyState title="No vendors invited" description="Add at least one vendor to issue." />
        ) : (
          <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">Vendor</th>
                  <th className="px-4 py-3">Email</th>
                  <th className="px-4 py-3">Status</th>
                  <th className="px-4 py-3">Communication</th>
                  {isDraft && canManage ? <th className="px-4 py-3" /> : null}
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {rfq.vendors.map((vendor: RfqVendor) => (
                  <tr key={vendor.id}>
                    <td className="px-4 py-3 font-medium text-slate-900">
                      {vendor.legalName}
                      <p className="text-xs text-slate-500">{vendor.vendorCode}</p>
                    </td>
                    <td className="px-4 py-3 text-slate-700">{vendor.email}</td>
                    <td className="px-4 py-3">
                      <StatusBadge status={vendor.vendorStatus} />
                    </td>
                    <td className="px-4 py-3">
                      <StatusBadge status={vendor.communicationStatus ?? 'QUEUED'} />
                      {vendor.sentAtUtc ? (
                        <p className="text-xs text-slate-500">{formatDate(vendor.sentAtUtc)}</p>
                      ) : null}
                    </td>
                    {isDraft && canManage ? (
                      <td className="px-4 py-3 text-right">
                        <button
                          type="button"
                          onClick={() => removeVendorMutation.mutate(vendor.vendorId)}
                          className="text-sm text-rose-700 hover:underline"
                        >
                          Remove
                        </button>
                      </td>
                    ) : null}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <section className="space-y-3">
        <h2 className="text-xl font-semibold text-slate-900">Communication history</h2>
        {rfq.communications.length === 0 ? (
          <EmptyState title="No communications yet" description="Send the RFQ to vendors to create records." />
        ) : (
          <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">Vendor</th>
                  <th className="px-4 py-3">Mode</th>
                  <th className="px-4 py-3">Status</th>
                  <th className="px-4 py-3">Recipient</th>
                  <th className="px-4 py-3">Attempts</th>
                  <th className="px-4 py-3">Error</th>
                  <th className="px-4 py-3" />
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {rfq.communications.map((comm) => (
                  <tr key={comm.id}>
                    <td className="px-4 py-3 text-slate-900">{comm.vendorName ?? '—'}</td>
                    <td className="px-4 py-3 text-slate-700">{comm.mode}</td>
                    <td className="px-4 py-3">
                      <StatusBadge status={comm.status} />
                    </td>
                    <td className="px-4 py-3 text-slate-700">{comm.recipient}</td>
                    <td className="px-4 py-3 text-slate-700">{comm.attemptCount}</td>
                    <td className="px-4 py-3 text-xs text-rose-700">{comm.lastError ?? ''}</td>
                    <td className="px-4 py-3 text-right">
                      {comm.status === 'FAILED' && canManage ? (
                        <button
                          type="button"
                          onClick={() => retryMutation.mutate(comm.id)}
                          disabled={retryMutation.isPending}
                          className="text-sm text-sky-700 hover:underline disabled:opacity-50"
                        >
                          Retry
                        </button>
                      ) : null}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <section className="space-y-3">
        <div className="flex flex-wrap items-end justify-between gap-3">
          <h2 className="text-xl font-semibold text-slate-900">Quotations</h2>
          <div className="flex flex-wrap gap-2">
            <Link
              to={`/quotation-comparison/${rfq.id}`}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
            >
              Compare quotations
            </Link>
            {canManage ? (
              <Link
                to={`/rfqs/${rfq.id}/quotations/new`}
                className="rounded-lg bg-sky-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-sky-800"
              >
                Record quotation
              </Link>
            ) : null}
          </div>
        </div>
        {quotationsQuery.isPending ? <LoadingBlock label="Loading quotations…" /> : null}
        {quotationsQuery.isError ? (
          <ErrorState
            message={
              quotationsQuery.error instanceof ApiError
                ? quotationsQuery.error.message
                : 'Could not load quotations.'
            }
          />
        ) : null}
        {quotationsQuery.data && quotationsQuery.data.items.length === 0 ? (
          <EmptyState title="No quotations recorded" description="Record vendor quotations for comparison." />
        ) : null}
        {quotationsQuery.data && quotationsQuery.data.items.length > 0 ? (
          <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">Vendor</th>
                  <th className="px-4 py-3">Quotation #</th>
                  <th className="px-4 py-3">Date</th>
                  <th className="px-4 py-3 text-right">Grand total</th>
                  <th className="px-4 py-3">Status</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {quotationsQuery.data.items.map((quotation) => (
                  <tr key={quotation.id}>
                    <td className="px-4 py-3 font-medium text-slate-900">
                      {quotation.legalName}
                      <p className="text-xs text-slate-500">{quotation.vendorCode}</p>
                    </td>
                    <td className="px-4 py-3 text-slate-700">
                      <Link to={`/quotations/${quotation.id}`} className="text-sky-700 hover:underline">
                        {quotation.quotationNumber ?? 'View'}
                      </Link>
                    </td>
                    <td className="px-4 py-3 text-slate-700">{formatDate(quotation.quotationDate)}</td>
                    <td className="px-4 py-3 text-right font-medium text-slate-900">
                      {formatMoney(quotation.grandTotal, quotation.currencyCode)}
                    </td>
                    <td className="px-4 py-3">
                      <StatusBadge status={quotation.status} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : null}
      </section>
    </div>
  )
}

async function downloadPdf(id: string, rfqNumber: string) {
  const token = localStorage.getItem('pm_access_token')
  const response = await fetch(`${API_BASE}/api/v1/rfqs/${id}/pdf`, {
    headers: token ? { Authorization: `Bearer ${token}` } : {},
  })
  if (!response.ok) {
    window.alert('Could not download PDF.')
    return
  }
  const contentType = response.headers.get('content-type') ?? ''
  if (!contentType.includes('application/pdf')) {
    window.alert('The server did not return a PDF. Please sign in again and retry.')
    return
  }
  const blob = await response.blob()
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = `${rfqNumber}.pdf`
  document.body.appendChild(link)
  link.click()
  link.remove()
  window.setTimeout(() => URL.revokeObjectURL(url), 1000)
}