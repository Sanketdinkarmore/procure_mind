import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatDate, formatMoney, humanize } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { StatusBadge } from '../../components/StatusBadge'
import { useAuth } from '../auth/AuthContext'
import { FINANCE_ROLES, hasAnyRole } from '../../lib/roles'
import { listVendors } from '../vendors/vendorsApi'
import { listPurchaseOrders } from '../purchase-orders/purchaseOrdersApi'
import { listInvoices, uploadInvoice } from './invoicesApi'
import type { InvoiceStatus } from '../../types/invoices'

const STATUS_FILTERS: (InvoiceStatus | '')[] = [
  '',
  'UPLOADED',
  'NEEDS_REVIEW',
  'MATCHED',
  'DISCREPANCY',
  'APPROVED_FOR_PAYMENT',
  'PARTIALLY_PAID',
  'PAID',
  'REJECTED',
]

export function InvoicesPage() {
  const { user } = useAuth()
  const canManage = hasAnyRole(user?.roles, FINANCE_ROLES)
  const [searchParams, setSearchParams] = useSearchParams()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [search, setSearch] = useState(searchParams.get('search') ?? '')
  const [status, setStatus] = useState(searchParams.get('status') ?? '')
  const page = Number(searchParams.get('page') ?? '1')

  const [showUpload, setShowUpload] = useState(false)
  const [vendorId, setVendorId] = useState('')
  const [purchaseOrderId, setPurchaseOrderId] = useState('')
  const [invoiceNumber, setInvoiceNumber] = useState('')
  const [invoiceDate, setInvoiceDate] = useState('')
  const [dueDate, setDueDate] = useState('')
  const [notes, setNotes] = useState('')
  const [file, setFile] = useState<File | null>(null)
  const [uploadError, setUploadError] = useState<string | null>(null)

  const query = useQuery({
    queryKey: ['invoices', search, status, page],
    queryFn: () => listInvoices({ search, status, page, pageSize: 20 }),
  })

  const vendors = useQuery({
    queryKey: ['vendors', 'invoice-options'],
    queryFn: () => listVendors({ page: 1, pageSize: 100 }),
  })

  const orders = useQuery({
    queryKey: ['purchase-orders', 'invoice-options'],
    queryFn: () => listPurchaseOrders({ page: 1, pageSize: 100 }),
  })

  const uploadMutation = useMutation({
    mutationFn: () =>
      uploadInvoice({
        vendorId,
        purchaseOrderId: purchaseOrderId || null,
        invoiceNumber,
        invoiceDate,
        dueDate,
        currencyCode: 'INR',
        notes,
        file: file as File,
      }),
    onSuccess: (invoice) => {
      setUploadError(null)
      void queryClient.invalidateQueries({ queryKey: ['invoices'] })
      navigate(`/invoices/${invoice.id}`)
    },
    onError: (error) => {
      setUploadError(
        error instanceof ApiError ? error.message : 'Could not upload the invoice.',
      )
    },
  })

  const updateFilters = (next: { search?: string; status?: string }) => {
    const params = new URLSearchParams(searchParams)
    if (next.search !== undefined) {
      if (next.search) params.set('search', next.search)
      else params.delete('search')
    }
    if (next.status !== undefined) {
      if (next.status) params.set('status', next.status)
      else params.delete('status')
    }
    params.set('page', '1')
    setSearchParams(params)
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold text-slate-900">Invoices</h1>
          <p className="mt-1 text-sm text-slate-600">
            Vendor invoices with AI extraction, three-way matching and payment tracking.
          </p>
        </div>
        {canManage ? (
          <button
            type="button"
            onClick={() => setShowUpload((value) => !value)}
            className="rounded-lg bg-sky-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-sky-800"
          >
            {showUpload ? 'Hide upload' : 'Upload invoice'}
          </button>
        ) : (
          <p className="max-w-sm text-xs text-slate-500">
            Invoices are uploaded, matched and approved by a finance officer or administrator. You
            can still view every invoice and its supporting document.
          </p>
        )}
      </div>

      {showUpload && canManage ? (
        <section className="space-y-3 rounded-2xl border border-slate-200 bg-white/80 p-4">
          <h2 className="text-sm font-semibold text-slate-900">Upload a vendor invoice</h2>
          <div className="grid gap-3 sm:grid-cols-2">
            <label className="text-sm text-slate-700">
              Vendor
              <select
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={vendorId}
                onChange={(event) => setVendorId(event.target.value)}
              >
                <option value="">Select a vendor…</option>
                {vendors.data?.items.map((vendor) => (
                  <option key={vendor.id} value={vendor.id}>
                    {vendor.legalName}
                  </option>
                ))}
              </select>
            </label>
            <label className="text-sm text-slate-700">
              Purchase order (optional, can be linked after extraction)
              <select
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={purchaseOrderId}
                onChange={(event) => setPurchaseOrderId(event.target.value)}
              >
                <option value="">No purchase order yet</option>
                {orders.data?.items
                  .filter((order) => !vendorId || order.vendorId === vendorId)
                  .map((order) => (
                    <option key={order.id} value={order.id}>
                      {order.poNumber} · {order.vendorName}
                    </option>
                  ))}
              </select>
            </label>
            <label className="text-sm text-slate-700">
              Invoice number (optional)
              <input
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={invoiceNumber}
                onChange={(event) => setInvoiceNumber(event.target.value)}
                placeholder="Leave blank to read it from the document"
              />
            </label>
            <label className="text-sm text-slate-700">
              Invoice file
              <input
                type="file"
                accept=".pdf,.txt,.md,.png,.jpg,.jpeg"
                className="mt-1 w-full text-sm"
                onChange={(event) => setFile(event.target.files?.[0] ?? null)}
              />
            </label>
            <label className="text-sm text-slate-700">
              Invoice date (optional)
              <input
                type="date"
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={invoiceDate}
                onChange={(event) => setInvoiceDate(event.target.value)}
              />
            </label>
            <label className="text-sm text-slate-700">
              Due date (optional)
              <input
                type="date"
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={dueDate}
                onChange={(event) => setDueDate(event.target.value)}
              />
            </label>
            <label className="text-sm text-slate-700 sm:col-span-2">
              Notes (optional)
              <input placeholder="Anything finance should know about this invoice"
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={notes}
                onChange={(event) => setNotes(event.target.value)}
              />
            </label>
          </div>
          {uploadError ? <ErrorState message={uploadError} /> : null}
          <div className="flex justify-end">
            <button
              type="button"
              disabled={!vendorId || !file || uploadMutation.isPending}
              onClick={() => uploadMutation.mutate()}
              className="rounded-lg bg-sky-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-50"
            >
              {uploadMutation.isPending ? 'Uploading…' : 'Upload invoice'}
            </button>
          </div>
        </section>
      ) : null}

      <div className="flex flex-wrap gap-3">
        <input
          className="w-64 rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm"
          placeholder="Search invoice number or vendor"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
          onBlur={() => updateFilters({ search })}
          onKeyDown={(event) => {
            if (event.key === 'Enter') updateFilters({ search })
          }}
        />
        <select
          className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm"
          value={status}
          onChange={(event) => {
            setStatus(event.target.value)
            updateFilters({ status: event.target.value })
          }}
        >
          {STATUS_FILTERS.map((value) => (
            <option key={value || 'all'} value={value}>
              {value ? humanize(value) : 'All statuses'}
            </option>
          ))}
        </select>
      </div>

      {query.isPending ? <LoadingBlock label="Loading invoices…" /> : null}
      {query.isError ? (
        <ErrorState
          message={
            query.error instanceof ApiError ? query.error.message : 'Could not load invoices.'
          }
        />
      ) : null}

      {query.data && query.data.items.length === 0 ? (
        <EmptyState
          title="No invoices yet"
          description="Upload a vendor invoice to extract its details, match it against the purchase order and accepted goods, then approve it for payment."
          action={
            canManage ? (
              <button
                type="button"
                onClick={() => setShowUpload(true)}
                className="rounded-lg bg-sky-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-sky-800"
              >
                Upload invoice
              </button>
            ) : undefined
          }
        />
      ) : null}

      {query.data && query.data.items.length > 0 ? (
        <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
          <table className="min-w-full divide-y divide-slate-200 text-sm">
            <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
              <tr>
                <th className="px-4 py-3">Invoice</th>
                <th className="px-4 py-3">Vendor</th>
                <th className="px-4 py-3">PO</th>
                <th className="px-4 py-3">Invoice date</th>
                <th className="px-4 py-3">Due</th>
                <th className="px-4 py-3 text-right">Total</th>
                <th className="px-4 py-3 text-right">Paid</th>
                <th className="px-4 py-3">Status</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {query.data.items.map((invoice) => (
                <tr key={invoice.id}>
                  <td className="px-4 py-3">
                    <Link
                      to={`/invoices/${invoice.id}`}
                      className="font-medium text-sky-700 hover:underline"
                    >
                      {invoice.invoiceNumber ?? 'Unnumbered invoice'}
                    </Link>
                    {invoice.isDuplicate ? (
                      <span className="ml-2 rounded-full bg-rose-100 px-2 py-0.5 text-xs font-medium text-rose-700">
                        duplicate
                      </span>
                    ) : null}
                  </td>
                  <td className="px-4 py-3 text-slate-700">{invoice.vendorName}</td>
                  <td className="px-4 py-3 text-slate-700">{invoice.poNumber ?? '—'}</td>
                  <td className="px-4 py-3 text-slate-700">{formatDate(invoice.invoiceDate)}</td>
                  <td className="px-4 py-3 text-slate-700">{formatDate(invoice.dueDate)}</td>
                  <td className="px-4 py-3 text-right font-medium text-slate-900">
                    {formatMoney(invoice.grandTotal, invoice.currencyCode)}
                  </td>
                  <td className="px-4 py-3 text-right text-slate-700">
                    {formatMoney(invoice.paidTotal, invoice.currencyCode)}
                  </td>
                  <td className="px-4 py-3">
                    <StatusBadge status={invoice.status} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : null}

      {query.data && query.data.totalPages > 1 ? (
        <div className="flex justify-end gap-2">
          <button
            type="button"
            disabled={page <= 1}
            className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm disabled:opacity-40"
            onClick={() => {
              const params = new URLSearchParams(searchParams)
              params.set('page', String(page - 1))
              setSearchParams(params)
            }}
          >
            Previous
          </button>
          <button
            type="button"
            disabled={page >= query.data.totalPages}
            className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm disabled:opacity-40"
            onClick={() => {
              const params = new URLSearchParams(searchParams)
              params.set('page', String(page + 1))
              setSearchParams(params)
            }}
          >
            Next
          </button>
        </div>
      ) : null}
    </div>
  )
}
