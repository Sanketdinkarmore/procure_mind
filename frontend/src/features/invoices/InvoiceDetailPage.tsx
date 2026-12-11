import { useEffect, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatDate, formatDateTime, formatMoney, humanize } from '../../lib/format'
import { ErrorState, LoadingBlock } from '../../components/Feedback'
import { StatusBadge } from '../../components/StatusBadge'
import {
  approveInvoice,
  downloadInvoiceDocument,
  extractInvoice,
  getInvoice,
  matchInvoice,
  recordInvoicePayment,
  rejectInvoice,
  resolveDiscrepancy,
  updateInvoice,
} from './invoicesApi'
import { useAuth } from '../auth/AuthContext'
import { FINANCE_ROLES, hasAnyRole } from '../../lib/roles'
import { listPurchaseOrders } from '../purchase-orders/purchaseOrdersApi'
import type { InvoiceLineInput } from '../../types/invoices'

type EditLine = {
  purchaseOrderItemId: string | null
  description: string
  quantity: string
  unitPrice: string
  taxRate: string
}

const EDITABLE = ['UPLOADED', 'PROCESSING', 'NEEDS_REVIEW', 'MATCHED', 'DISCREPANCY']

export function InvoiceDetailPage() {
  const { id } = useParams<{ id: string }>()
  const { user } = useAuth()
  const canManage = hasAnyRole(user?.roles, FINANCE_ROLES)
  const queryClient = useQueryClient()

  const query = useQuery({
    queryKey: ['invoice', id],
    queryFn: () => getInvoice(id as string),
    enabled: Boolean(id),
  })

  const invoice = query.data
  const [actionError, setActionError] = useState<string | null>(null)

  const [purchaseOrderId, setPurchaseOrderId] = useState('')
  const [invoiceNumber, setInvoiceNumber] = useState('')
  const [invoiceDate, setInvoiceDate] = useState('')
  const [dueDate, setDueDate] = useState('')
  const [currencyCode, setCurrencyCode] = useState('INR')
  const [subtotal, setSubtotal] = useState('0')
  const [taxTotal, setTaxTotal] = useState('0')
  const [discountTotal, setDiscountTotal] = useState('0')
  const [grandTotal, setGrandTotal] = useState('0')
  const [notes, setNotes] = useState('')
  const [lines, setLines] = useState<EditLine[]>([])

  const [changeReason, setChangeReason] = useState('')
  const [approvalComment, setApprovalComment] = useState('')
  const [rejectReason, setRejectReason] = useState('')
  const [resolutionReason, setResolutionReason] = useState('')

  const [paymentReference, setPaymentReference] = useState('')
  const [paymentDate, setPaymentDate] = useState(new Date().toISOString().slice(0, 10))
  const [paymentAmount, setPaymentAmount] = useState('')
  const [paymentMethod, setPaymentMethod] = useState('BankTransfer')

  const purchaseOrders = useQuery({
    queryKey: ['purchase-orders', 'invoice-link', invoice?.vendorId],
    queryFn: () => listPurchaseOrders({ page: 1, pageSize: 100 }),
    enabled: Boolean(invoice),
  })

  useEffect(() => {
    if (!invoice) return
    setPurchaseOrderId(invoice.purchaseOrderId ?? '')
    setInvoiceNumber(invoice.invoiceNumber ?? '')
    setInvoiceDate(invoice.invoiceDate ?? '')
    setDueDate(invoice.dueDate ?? '')
    setCurrencyCode(invoice.currencyCode)
    setSubtotal(String(invoice.subtotal))
    setTaxTotal(String(invoice.taxTotal))
    setDiscountTotal(String(invoice.discountTotal))
    setGrandTotal(String(invoice.grandTotal))
    setNotes(invoice.notes ?? '')
    setLines(
      invoice.items.map((item) => ({
        purchaseOrderItemId: item.purchaseOrderItemId,
        description: item.description,
        quantity: String(item.quantity),
        unitPrice: String(item.unitPrice),
        taxRate: String(item.taxRate),
      })),
    )
  }, [invoice])

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: ['invoice', id] })
    void queryClient.invalidateQueries({ queryKey: ['invoices'] })
  }

  const fail = (label: string) => (error: unknown) => {
    setActionError(error instanceof ApiError ? error.message : label)
  }

  const extractMutation = useMutation({
    mutationFn: () => extractInvoice(id as string),
    onSuccess: () => {
      setActionError(null)
      invalidate()
    },
    onError: fail('Could not extract the invoice.'),
  })

  const matchMutation = useMutation({
    mutationFn: () => matchInvoice(id as string),
    onSuccess: () => {
      setActionError(null)
      invalidate()
    },
    onError: fail('Could not run three-way matching.'),
  })

  const saveMutation = useMutation({
    mutationFn: () => {
      if (!changeReason.trim()) {
        return Promise.reject(new Error('A reason is required when changing invoice data.'))
      }
      return updateInvoice(id as string, {
        purchaseOrderId: purchaseOrderId || null,
        invoiceNumber: invoiceNumber || null,
        invoiceDate: invoiceDate || null,
        dueDate: dueDate || null,
        currencyCode,
        subtotal: Number(subtotal) || 0,
        taxTotal: Number(taxTotal) || 0,
        discountTotal: Number(discountTotal) || 0,
        grandTotal: Number(grandTotal) || 0,
        notes: notes || null,
        reason: changeReason.trim(),
        items: lines.map<InvoiceLineInput>((line) => ({
          purchaseOrderItemId: line.purchaseOrderItemId,
          description: line.description,
          quantity: Number(line.quantity) || 0,
          unitPrice: Number(line.unitPrice) || 0,
          taxRate: Number(line.taxRate) || 0,
          lineTotal: null,
        })),
      })
    },
    onSuccess: () => {
      setActionError(null)
      setChangeReason('')
      invalidate()
    },
    onError: fail('Could not save the invoice.'),
  })

  const approveMutation = useMutation({
    mutationFn: () => approveInvoice(id as string, approvalComment.trim() || null),
    onSuccess: () => {
      setActionError(null)
      setApprovalComment('')
      invalidate()
    },
    onError: fail('Could not approve the invoice.'),
  })

  const rejectMutation = useMutation({
    mutationFn: () => {
      if (!rejectReason.trim()) {
        return Promise.reject(new Error('A reason is required to reject an invoice.'))
      }
      return rejectInvoice(id as string, rejectReason.trim())
    },
    onSuccess: () => {
      setActionError(null)
      setRejectReason('')
      invalidate()
    },
    onError: fail('Could not reject the invoice.'),
  })

  const resolveMutation = useMutation({
    mutationFn: (input: { discrepancyId: string; reason: string }) =>
      resolveDiscrepancy(id as string, input.discrepancyId, input.reason),
    onSuccess: () => {
      setActionError(null)
      invalidate()
    },
    onError: fail('Could not resolve the discrepancy.'),
  })

  const paymentMutation = useMutation({
    mutationFn: () =>
      recordInvoicePayment(id as string, {
        paymentReference,
        paymentDate,
        amount: Number(paymentAmount) || 0,
        paymentMethod,
      }),
    onSuccess: () => {
      setActionError(null)
      setPaymentReference('')
      setPaymentAmount('')
      invalidate()
    },
    onError: fail('Could not record the payment.'),
  })

  if (query.isPending) return <LoadingBlock label="Loading invoice…" />
  if (query.isError) {
    return (
      <ErrorState
        message={query.error instanceof ApiError ? query.error.message : 'Could not load invoice.'}
      />
    )
  }
  if (!invoice) return null

  const latestMatch = invoice.matchingResults[0]
  const unresolved = latestMatch?.discrepancies.filter((item) => !item.isResolved).length ?? 0
  const canPay = ['APPROVED_FOR_PAYMENT', 'PARTIALLY_PAID'].includes(invoice.status)

  return (
    <div className="space-y-6">
      <div>
        <Link to="/invoices" className="text-sm text-sky-700 hover:underline">
          ← Invoices
        </Link>
        <div className="mt-2 flex flex-wrap items-center justify-between gap-3">
          <div>
            <h1 className="text-2xl font-semibold text-slate-900">
              {invoice.invoiceNumber ?? 'Unnumbered invoice'}
            </h1>
            <p className="mt-1 text-sm text-slate-600">
              {invoice.vendorName} · {invoice.poNumber ?? 'No purchase order linked'}
            </p>
          </div>
          <div className="flex flex-wrap items-center gap-2">
            <StatusBadge status={invoice.status} />
            <button
              type="button"
              onClick={() => void downloadInvoiceDocument(invoice)}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
            >
              Download file
            </button>
            <button
              type="button"
              onClick={() => extractMutation.mutate()}
              disabled={
                extractMutation.isPending || !canManage || !EDITABLE.includes(invoice.status)
              }
              className="rounded-lg border border-sky-300 bg-white px-3 py-1.5 text-sm font-medium text-sky-700 hover:bg-sky-50 disabled:opacity-50"
            >
              {extractMutation.isPending ? 'Extracting…' : 'Extract with AI'}
            </button>
            <button
              type="button"
              onClick={() => matchMutation.mutate()}
              disabled={matchMutation.isPending || !canManage || !invoice.purchaseOrderId}
              className="rounded-lg bg-sky-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-50"
            >
              {matchMutation.isPending ? 'Matching…' : 'Run three-way match'}
            </button>
          </div>
        </div>
      </div>

      {actionError ? <ErrorState message={actionError} /> : null}
      {!canManage ? (
        <div className="rounded-xl border border-sky-200 bg-sky-50 px-4 py-3 text-sm text-sky-900">
          Invoices are extracted, matched, approved and paid by a finance officer or administrator.
          You can view this invoice and download its document.
        </div>
      ) : null}
      {invoice.extractionError ? (
        <div className="rounded-xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-900">
          Last extraction attempt: {invoice.extractionError}
        </div>
      ) : null}
      {invoice.isDuplicate ? (
        <div className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800">
          This invoice number already exists for this vendor. Duplicates cannot be approved for
          payment.
        </div>
      ) : null}

      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <SummaryCard label="Invoice total" value={formatMoney(invoice.grandTotal, invoice.currencyCode)} />
        <SummaryCard label="Paid" value={formatMoney(invoice.paidTotal, invoice.currencyCode)} />
        <SummaryCard label="Remaining" value={formatMoney(invoice.remainingAmount, invoice.currencyCode)} />
        <SummaryCard
          label="Extraction"
          value={
            invoice.extractionProvider
              ? `${invoice.extractionProvider}${invoice.extractionDurationMs ? ` · ${invoice.extractionDurationMs} ms` : ''}`
              : 'Not extracted'
          }
          hint={invoice.extractionModel ?? undefined}
        />
      </div>

      <div className="grid gap-4 sm:grid-cols-3">
        <Info label="Invoice date" value={formatDate(invoice.invoiceDate)} />
        <Info label="Due date" value={formatDate(invoice.dueDate)} />
        <Info label="Uploaded by" value={invoice.uploadedByName} hint={formatDateTime(invoice.createdAtUtc)} />
      </div>

      <section className="rounded-2xl border border-slate-200 bg-white/80 p-4">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h2 className="text-sm font-semibold text-slate-900">Three-way matching</h2>
          {latestMatch ? (
            <span className="text-xs text-slate-500">
              Last run {formatDateTime(latestMatch.calculatedAtUtc)} by {latestMatch.calculatedByName}
            </span>
          ) : (
            <span className="text-xs text-slate-500">Not matched yet</span>
          )}
        </div>

        {latestMatch ? (
          <>
            <div className="mt-3 grid gap-3 sm:grid-cols-3">
              <Info
                label="Expected subtotal"
                value={formatMoney(latestMatch.expectedSubtotal, invoice.currencyCode)}
              />
              <Info
                label="Expected tax"
                value={formatMoney(latestMatch.expectedTaxTotal, invoice.currencyCode)}
              />
              <Info
                label="Expected total"
                value={formatMoney(latestMatch.expectedGrandTotal, invoice.currencyCode)}
              />
            </div>

            {latestMatch.discrepancies.length > 0 ? (
              <label className="mt-3 block text-sm text-slate-700">
                Resolution reason (recorded in the audit trail)
                <input
                  className="mt-1 w-full max-w-md rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                  value={resolutionReason}
                  onChange={(event) => setResolutionReason(event.target.value)}
                  placeholder="Why is this exception acceptable?"
                />
              </label>
            ) : null}

            {latestMatch.discrepancies.length === 0 ? (
              <p className="mt-3 rounded-lg bg-emerald-50 px-3 py-2 text-sm text-emerald-800">
                The invoice matches the purchase order and the accepted goods.
              </p>
            ) : (
              <div className="mt-3 overflow-hidden rounded-xl border border-slate-200">
                <table className="min-w-full divide-y divide-slate-200 text-sm">
                  <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                    <tr>
                      <th className="px-3 py-2">Type</th>
                      <th className="px-3 py-2">Severity</th>
                      <th className="px-3 py-2">Expected</th>
                      <th className="px-3 py-2">Actual</th>
                      <th className="px-3 py-2">Explanation</th>
                      <th className="px-3 py-2" />
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {latestMatch.discrepancies.map((discrepancy) => (
                      <tr key={discrepancy.id}>
                        <td className="px-3 py-2 font-medium text-slate-800">
                          {humanize(discrepancy.type)}
                        </td>
                        <td className="px-3 py-2 text-slate-700">
                          {humanize(discrepancy.severity)}
                        </td>
                        <td className="px-3 py-2 text-slate-700">{discrepancy.expectedValue}</td>
                        <td className="px-3 py-2 text-slate-700">{discrepancy.actualValue}</td>
                        <td className="px-3 py-2 text-slate-600">{discrepancy.explanation}</td>
                        <td className="px-3 py-2 text-right">
                          {discrepancy.isResolved ? (
                            <span className="text-xs text-emerald-700">
                              Resolved: {discrepancy.resolutionReason}
                            </span>
                          ) : (
                            <button
                              type="button"
                              className="text-xs font-medium text-sky-700 hover:underline disabled:opacity-40"
                              disabled={!canManage || !resolutionReason.trim()}
                              onClick={() =>
                                resolveMutation.mutate({
                                  discrepancyId: discrepancy.id,
                                  reason: resolutionReason.trim(),
                                })
                              }
                            >
                              Resolve
                            </button>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </>
        ) : (
          <p className="mt-3 text-sm text-slate-600">
            Link a purchase order, then run matching to compare the invoice with the order and the
            accepted goods.
          </p>
        )}

        {unresolved > 0 ? (
          <p className="mt-3 text-xs text-amber-800">
            {unresolved} unresolved discrepancy{unresolved === 1 ? '' : 'ies'} block approval.
          </p>
        ) : null}

        <div className="mt-4 grid gap-3 sm:grid-cols-2">
          <Field label="Approval comment (optional)">
            <div className="flex gap-2">
              <input
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={approvalComment}
                onChange={(event) => setApprovalComment(event.target.value)}
                placeholder="Reason for approving"
              />
              <button
                type="button"
                disabled={
                  approveMutation.isPending ||
                  !canManage ||
                  !latestMatch ||
                  unresolved > 0 ||
                  ['APPROVED_FOR_PAYMENT', 'PARTIALLY_PAID', 'PAID', 'REJECTED'].includes(
                    invoice.status,
                  )
                }
                onClick={() => approveMutation.mutate()}
                className="whitespace-nowrap rounded-lg bg-emerald-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-emerald-800 disabled:opacity-50"
              >
                {approveMutation.isPending ? 'Approving…' : 'Approve for payment'}
              </button>
            </div>
          </Field>
          <Field label="Rejection reason">
            <div className="flex gap-2">
              <input
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={rejectReason}
                onChange={(event) => setRejectReason(event.target.value)}
                placeholder="Why is this invoice rejected?"
              />
              <button
                type="button"
                disabled={
                  rejectMutation.isPending ||
                  !canManage ||
                  !rejectReason.trim() ||
                  ['PAID', 'PARTIALLY_PAID', 'REJECTED'].includes(invoice.status)
                }
                onClick={() => rejectMutation.mutate()}
                className="whitespace-nowrap rounded-lg border border-rose-300 px-3 py-1.5 text-sm font-medium text-rose-700 hover:bg-rose-50 disabled:opacity-50"
              >
                Reject invoice
              </button>
            </div>
          </Field>
        </div>
      </section>

      {EDITABLE.includes(invoice.status) ? (
        <section className="space-y-3 rounded-2xl border border-slate-200 bg-white/80 p-4">
          <h2 className="text-sm font-semibold text-slate-900">Review the extracted data</h2>
          <div className="grid gap-3 sm:grid-cols-3">
            <Field label="Purchase order">
              <select
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={purchaseOrderId}
                onChange={(event) => setPurchaseOrderId(event.target.value)}
              >
                <option value="">Not linked</option>
                {purchaseOrders.data?.items
                  .filter((order) => order.vendorId === invoice.vendorId)
                  .map((order) => (
                    <option key={order.id} value={order.id}>
                      {order.poNumber} · {order.status}
                    </option>
                  ))}
              </select>
            </Field>
            <Field label="Invoice number">
              <input placeholder="INV-2026-0042"
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={invoiceNumber}
                onChange={(event) => setInvoiceNumber(event.target.value)}
              />
            </Field>
            <Field label="Invoice date">
              <input
                type="date"
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={invoiceDate}
                onChange={(event) => setInvoiceDate(event.target.value)}
              />
            </Field>
            <Field label="Due date">
              <input
                type="date"
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={dueDate}
                onChange={(event) => setDueDate(event.target.value)}
              />
            </Field>
            <Field label="Currency">
              <input placeholder="INR"
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={currencyCode}
                onChange={(event) => setCurrencyCode(event.target.value.toUpperCase())}
              />
            </Field>
            <Field label="Subtotal">
              <input placeholder="0.00"
                type="number"
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={subtotal}
                onChange={(event) => setSubtotal(event.target.value)}
              />
            </Field>
            <Field label="Tax total">
              <input placeholder="0.00"
                type="number"
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={taxTotal}
                onChange={(event) => setTaxTotal(event.target.value)}
              />
            </Field>
            <Field label="Discount total">
              <input placeholder="0.00"
                type="number"
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={discountTotal}
                onChange={(event) => setDiscountTotal(event.target.value)}
              />
            </Field>
            <Field label="Grand total">
              <input placeholder="0.00"
                type="number"
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={grandTotal}
                onChange={(event) => setGrandTotal(event.target.value)}
              />
            </Field>
            <Field label="Notes">
              <input placeholder="Internal note for finance"
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={notes}
                onChange={(event) => setNotes(event.target.value)}
              />
            </Field>
          </div>

          <div className="overflow-hidden rounded-xl border border-slate-200">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-3 py-2">Description</th>
                  <th className="px-3 py-2">Quantity</th>
                  <th className="px-3 py-2">Unit price</th>
                  <th className="px-3 py-2">Tax %</th>
                  <th className="px-3 py-2" />
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {lines.map((line, index) => (
                  <tr key={index}>
                    <td className="px-3 py-2">
                      <input placeholder="Item description from the invoice"
                        className="w-full rounded border border-slate-200 px-2 py-1 text-sm"
                        value={line.description}
                        onChange={(event) =>
                          setLines((current) =>
                            current.map((item, itemIndex) =>
                              itemIndex === index
                                ? { ...item, description: event.target.value }
                                : item,
                            ),
                          )
                        }
                      />
                    </td>
                    {(['quantity', 'unitPrice', 'taxRate'] as const).map((field) => (
                      <td key={field} className="px-3 py-2">
                        <input placeholder="0.00"
                          type="number"
                          className="w-24 rounded border border-slate-200 px-2 py-1 text-sm"
                          value={line[field]}
                          onChange={(event) =>
                            setLines((current) =>
                              current.map((item, itemIndex) =>
                                itemIndex === index
                                  ? { ...item, [field]: event.target.value }
                                  : item,
                              ),
                            )
                          }
                        />
                      </td>
                    ))}
                    <td className="px-3 py-2 text-right">
                      <button
                        type="button"
                        className="text-xs text-rose-700 hover:underline"
                        onClick={() =>
                          setLines((current) => current.filter((_, i) => i !== index))
                        }
                      >
                        Remove
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className="flex flex-wrap items-end justify-between gap-3">
            <button
              type="button"
              className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
              onClick={() =>
                setLines((current) => [
                  ...current,
                  {
                    purchaseOrderItemId: null,
                    description: '',
                    quantity: '1',
                    unitPrice: '0',
                    taxRate: '0',
                  },
                ])
              }
            >
              Add line
            </button>
            <div className="flex flex-1 items-end justify-end gap-2">
              <Field label="Reason for change">
                <input
                  className="w-64 rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                  value={changeReason}
                  onChange={(event) => setChangeReason(event.target.value)}
                  placeholder="Recorded in the audit trail"
                />
              </Field>
              <button
                type="button"
                disabled={saveMutation.isPending || !canManage || !changeReason.trim()}
                onClick={() => saveMutation.mutate()}
                className="rounded-lg bg-slate-800 px-3 py-1.5 text-sm font-medium text-white hover:bg-slate-900 disabled:opacity-50"
              >
                {saveMutation.isPending ? 'Saving…' : 'Save changes'}
              </button>
            </div>
          </div>
        </section>
      ) : null}

      {canPay ? (
        <section className="space-y-3 rounded-2xl border border-slate-200 bg-white/80 p-4">
          <h2 className="text-sm font-semibold text-slate-900">Record a payment</h2>
          <div className="grid gap-3 sm:grid-cols-4">
            <Field label="Reference">
              <input placeholder="PAY-2026-0001"
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={paymentReference}
                onChange={(event) => setPaymentReference(event.target.value)}
              />
            </Field>
            <Field label="Payment date">
              <input
                type="date"
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={paymentDate}
                onChange={(event) => setPaymentDate(event.target.value)}
              />
            </Field>
            <Field label="Amount">
              <input placeholder="Amount paid"
                type="number"
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={paymentAmount}
                onChange={(event) => setPaymentAmount(event.target.value)}
              />
            </Field>
            <Field label="Method">
              <select
                className="w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                value={paymentMethod}
                onChange={(event) => setPaymentMethod(event.target.value)}
              >
                <option value="BankTransfer">Bank transfer</option>
                <option value="Cheque">Cheque</option>
                <option value="Cash">Cash</option>
                <option value="Card">Card</option>
              </select>
            </Field>
          </div>
          <div className="flex justify-end">
            <button
              type="button"
              disabled={
                paymentMutation.isPending || !canManage || !paymentReference || !paymentAmount
              }
              onClick={() => paymentMutation.mutate()}
              className="rounded-lg bg-sky-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-50"
            >
              {paymentMutation.isPending ? 'Recording…' : 'Record payment'}
            </button>
          </div>
        </section>
      ) : null}

      <section className="rounded-2xl border border-slate-200 bg-white/80 p-4">
        <h2 className="text-sm font-semibold text-slate-900">Payments</h2>
        {invoice.payments.length === 0 ? (
          <p className="mt-2 text-sm text-slate-600">No payments recorded.</p>
        ) : (
          <table className="mt-2 min-w-full divide-y divide-slate-200 text-sm">
            <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
              <tr>
                <th className="px-3 py-2">Reference</th>
                <th className="px-3 py-2">Date</th>
                <th className="px-3 py-2">Method</th>
                <th className="px-3 py-2">Recorded by</th>
                <th className="px-3 py-2 text-right">Amount</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {invoice.payments.map((payment) => (
                <tr key={payment.id}>
                  <td className="px-3 py-2 font-medium text-slate-800">{payment.paymentReference}</td>
                  <td className="px-3 py-2 text-slate-700">{formatDate(payment.paymentDate)}</td>
                  <td className="px-3 py-2 text-slate-700">{payment.paymentMethod}</td>
                  <td className="px-3 py-2 text-slate-700">{payment.recordedByName}</td>
                  <td className="px-3 py-2 text-right text-slate-900">
                    {formatMoney(payment.amount, payment.currencyCode)}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>

      <section className="rounded-2xl border border-slate-200 bg-white/80 p-4">
        <h2 className="text-sm font-semibold text-slate-900">Finance decisions</h2>
        {invoice.approvals.length === 0 ? (
          <p className="mt-2 text-sm text-slate-600">No decisions recorded.</p>
        ) : (
          <ul className="mt-2 space-y-2 text-sm">
            {invoice.approvals.map((approval) => (
              <li key={approval.id} className="rounded-lg bg-slate-50 px-3 py-2">
                <span className="font-medium text-slate-800">{humanize(approval.decision)}</span> by{' '}
                {approval.approverName} · {formatDateTime(approval.decidedAtUtc)}
                {approval.comments ? (
                  <span className="block text-slate-600">{approval.comments}</span>
                ) : null}
              </li>
            ))}
          </ul>
        )}
      </section>
    </div>
  )
}

function SummaryCard({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <div className="rounded-2xl border border-slate-200 bg-white/80 p-4">
      <p className="text-xs uppercase tracking-wide text-slate-500">{label}</p>
      <p className="mt-1 text-lg font-semibold text-slate-900">{value}</p>
      {hint ? <p className="text-xs text-slate-500">{hint}</p> : null}
    </div>
  )
}

function Info({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <div className="rounded-xl bg-slate-50 px-3 py-2">
      <p className="text-xs uppercase tracking-wide text-slate-500">{label}</p>
      <p className="mt-0.5 text-sm font-medium text-slate-800">{value}</p>
      {hint ? <p className="text-xs text-slate-500">{hint}</p> : null}
    </div>
  )
}

function Field({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <label className="text-sm text-slate-700">
      {label}
      <div className="mt-1">{children}</div>
    </label>
  )
}
