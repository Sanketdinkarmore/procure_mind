import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatDate } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { StatusBadge } from '../../components/StatusBadge'
import type { VendorStatus } from '../../types/vendors'
import { changeVendorStatus, getVendor } from './vendorsApi'
import { apiRequest } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import { useAuth } from '../auth/AuthContext'
import { MANAGE_ROLES, hasAnyRole } from '../../lib/roles'

type HistoryItem = {
  rfqId: string
  rfqNumber: string
  status: string
  currencyCode: string
  closingDate: string
  invitedAtUtc: string
  communicationStatus: string | null
}

type HistoryPage = {
  items: HistoryItem[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

function token() {
  return getAccessToken()
}

function getVendorHistory(vendorId: string, page: number) {
  return apiRequest<HistoryPage>(`/api/v1/vendors/${vendorId}/history?page=${page}&pageSize=10`, {
    token: token(),
  })
}

const STATUSES: VendorStatus[] = ['ACTIVE', 'UNDER_REVIEW', 'INACTIVE', 'BLOCKED']

export function VendorDetailPage() {
  const { id } = useParams<{ id: string }>()
  const { user } = useAuth()
  const canWrite = hasAnyRole(user?.roles, MANAGE_ROLES)
  const queryClient = useQueryClient()
  const [newStatus, setNewStatus] = useState<VendorStatus>('ACTIVE')
  const [reason, setReason] = useState('')
  const [statusError, setStatusError] = useState<string | null>(null)
  const historyPage = 1

  const vendorQuery = useQuery({
    queryKey: ['vendor', id],
    queryFn: () => getVendor(id as string),
    enabled: Boolean(id),
  })

  const historyQuery = useQuery({
    queryKey: ['vendor-history', id, historyPage],
    queryFn: () => getVendorHistory(id as string, historyPage),
    enabled: Boolean(id),
  })

  const statusMutation = useMutation({
    mutationFn: () =>
      changeVendorStatus(id as string, {
        status: newStatus,
        reason: reason.trim() || null,
      }),
    onSuccess: (vendor) => {
      queryClient.setQueryData(['vendor', id], vendor)
      void queryClient.invalidateQueries({ queryKey: ['vendors'] })
      setStatusError(null)
      setReason('')
    },
    onError: (error) => {
      setStatusError(error instanceof ApiError ? error.message : 'Could not change status.')
    },
  })

  if (!id) return null
  if (vendorQuery.isPending) return <LoadingBlock label="Loading vendor…" />
  if (vendorQuery.isError || !vendorQuery.data) {
    return (
      <ErrorState
        message={
          vendorQuery.error instanceof ApiError
            ? vendorQuery.error.message
            : 'Could not load the vendor.'
        }
      />
    )
  }

  const vendor = vendorQuery.data

  return (
    <div className="space-y-6">
      <div>
        <Link to="/vendors" className="text-sm text-sky-700 hover:underline">
          ← Back to vendors
        </Link>
        <div className="mt-2 flex flex-wrap items-center gap-3">
          <h1 className="text-3xl font-semibold text-slate-900">{vendor.legalName}</h1>
          <StatusBadge status={vendor.status} />
        </div>
        <p className="mt-1 text-sm text-slate-500">{vendor.vendorCode}</p>
      </div>

      <div className="grid gap-6 md:grid-cols-2">
        <section className="rounded-2xl border border-slate-200 bg-white/80 p-6">
          <h2 className="text-lg font-medium text-slate-900">Contact</h2>
          <dl className="mt-3 space-y-2 text-sm text-slate-700">
            <div><dt className="font-medium">Contact person</dt><dd>{vendor.contactPerson}</dd></div>
            <div><dt className="font-medium">Email</dt><dd>{vendor.email}</dd></div>
            <div><dt className="font-medium">Phone</dt><dd>{vendor.phone ?? '—'}</dd></div>
            <div><dt className="font-medium">Address</dt><dd>{vendor.address ?? '—'}</dd></div>
            <div><dt className="font-medium">Country</dt><dd>{vendor.country}</dd></div>
          </dl>
        </section>

        <section className="rounded-2xl border border-slate-200 bg-white/80 p-6">
          <h2 className="text-lg font-medium text-slate-900">Business</h2>
          <dl className="mt-3 space-y-2 text-sm text-slate-700">
            <div><dt className="font-medium">Category</dt><dd>{vendor.category ?? '—'}</dd></div>
            <div><dt className="font-medium">Tax identifier</dt><dd>{vendor.taxIdentifier ?? '—'}</dd></div>
            <div><dt className="font-medium">Payment terms</dt><dd>{vendor.paymentTerms ?? '—'}</dd></div>
            <div><dt className="font-medium">Notes</dt><dd>{vendor.notes ?? '—'}</dd></div>
            <div><dt className="font-medium">Created</dt><dd>{formatDate(vendor.createdAtUtc)}</dd></div>
          </dl>
        </section>
      </div>

      {canWrite ? (
        <section className="rounded-2xl border border-slate-200 bg-white/80 p-6">
          <h2 className="text-lg font-medium text-slate-900">Change status</h2>
        <div className="mt-3 flex flex-wrap items-end gap-3">
          <label className="text-sm text-slate-700">
            <span className="mb-1 block font-medium">New status</span>
            <select
              className="rounded-lg border border-slate-300 bg-white px-3 py-2"
              value={newStatus}
              onChange={(event) => setNewStatus(event.target.value as VendorStatus)}
            >
              {STATUSES.map((value) => (
                <option key={value} value={value}>
                  {value.replace('_', ' ')}
                </option>
              ))}
            </select>
          </label>
          <label className="flex-1 text-sm text-slate-700">
            <span className="mb-1 block font-medium">Reason (required for override)</span>
            <input placeholder="Why the status is changing (recorded in the audit trail)"
              className="w-full rounded-lg border border-slate-300 px-3 py-2"
              value={reason}
              onChange={(event) => setReason(event.target.value)}
            />
          </label>
          <button
            type="button"
            disabled={statusMutation.isPending}
            onClick={() => statusMutation.mutate()}
            className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-60"
          >
            {statusMutation.isPending ? 'Saving…' : 'Apply'}
          </button>
        </div>
        {statusError ? <p className="mt-2 text-xs text-rose-600">{statusError}</p> : null}
      </section>
      ) : null}

      <section className="rounded-2xl border border-slate-200 bg-white/80 p-6">
        <div className="flex items-center justify-between">
          <h2 className="text-lg font-medium text-slate-900">RFQ participation</h2>
          {canWrite ? (
            <Link
              to={`/vendors/${id}/edit`}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
            >
              Edit vendor
            </Link>
          ) : null}
        </div>

        {historyQuery.isPending ? <LoadingBlock label="Loading history…" /> : null}
        {historyQuery.isError ? (
          <ErrorState
            message={
              historyQuery.error instanceof ApiError
                ? historyQuery.error.message
                : 'Could not load RFQ history.'
            }
          />
        ) : null}

        {historyQuery.data && historyQuery.data.items.length === 0 ? (
          <EmptyState title="No RFQ invitations yet" description="This vendor has not been invited to any RFQ." />
        ) : null}

        {historyQuery.data && historyQuery.data.items.length > 0 ? (
          <div className="mt-4 overflow-hidden rounded-xl border border-slate-200">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">RFQ</th>
                  <th className="px-4 py-3">Status</th>
                  <th className="px-4 py-3">Communication</th>
                  <th className="px-4 py-3">Closing date</th>
                  <th className="px-4 py-3">Invited</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {historyQuery.data.items.map((item) => (
                  <tr key={item.rfqId}>
                    <td className="px-4 py-3 font-medium text-slate-900">{item.rfqNumber}</td>
                    <td className="px-4 py-3 text-slate-700">{item.status}</td>
                    <td className="px-4 py-3 text-slate-700">{item.communicationStatus ?? '—'}</td>
                    <td className="px-4 py-3 text-slate-700">{item.closingDate}</td>
                    <td className="px-4 py-3 text-slate-700">{formatDate(item.invitedAtUtc)}</td>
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