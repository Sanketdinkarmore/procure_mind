import { useMemo, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatDate, formatDateTime, formatMoney } from '../../lib/format'
import { AttachmentsSection } from '../../components/AttachmentsSection'
import { ErrorState, LoadingBlock } from '../../components/Feedback'
import { StatusBadge } from '../../components/StatusBadge'
import { useAuth } from '../auth/AuthContext'
import { FINANCE_ROLES, MANAGE_ROLES, hasAnyRole } from '../../lib/roles'
import {
  amendPurchaseOrder,
  approvePurchaseOrder,
  cancelPurchaseOrder,
  closePurchaseOrder,
  createGoodsReceipt,
  downloadPurchaseOrderPdf,
  getPurchaseOrder,
  issuePurchaseOrder,
  retryPurchaseOrderCommunication,
  sendPurchaseOrder,
  submitPurchaseOrder,
} from './purchaseOrdersApi'
import type { PurchaseOrderItem } from '../../types/purchaseOrders'

type ReceiptDraft = { received: string; damaged: string; rejected: string }

const AMENDABLE = ['APPROVED', 'ISSUED', 'PARTIALLY_RECEIVED', 'FULLY_RECEIVED']

export function PurchaseOrderDetailPage() {
  const { id } = useParams<{ id: string }>()
  const { user } = useAuth()
  const roles = user?.roles ?? []
  const canManage = hasAnyRole(roles, MANAGE_ROLES)
  const canApprove = hasAnyRole(roles, FINANCE_ROLES)
  const queryClient = useQueryClient()
  const [actionError, setActionError] = useState<string | null>(null)
  const [showAmend, setShowAmend] = useState(false)
  const [amendReason, setAmendReason] = useState('')
  const [amendExpected, setAmendExpected] = useState('')
  const [amendPaymentTerms, setAmendPaymentTerms] = useState('')
  const [amendTerms, setAmendTerms] = useState('')
  const [amendNotes, setAmendNotes] = useState('')
  const [receiptDraft, setReceiptDraft] = useState<Record<string, ReceiptDraft>>({})
  const [receivedDate, setReceivedDate] = useState('')
  const [deliveryReference, setDeliveryReference] = useState('')
  const [receiptNotes, setReceiptNotes] = useState('')

  const query = useQuery({
    queryKey: ['purchase-order', id],
    queryFn: () => getPurchaseOrder(id!),
    enabled: Boolean(id),
  })

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: ['purchase-order', id] })
    void queryClient.invalidateQueries({ queryKey: ['purchase-orders'] })
  }

  const fail = (message: string) => (error: unknown) =>
    setActionError(error instanceof ApiError ? error.message : message)

  const submitMutation = useMutation({
    mutationFn: () => submitPurchaseOrder(id!),
    onSuccess: () => {
      setActionError(null)
      invalidate()
    },
    onError: fail('Could not submit the purchase order.'),
  })
  const approveMutation = useMutation({
    mutationFn: () => approvePurchaseOrder(id!, null),
    onSuccess: () => {
      setActionError(null)
      invalidate()
    },
    onError: fail('Could not approve the purchase order.'),
  })
  const issueMutation = useMutation({
    mutationFn: () => issuePurchaseOrder(id!),
    onSuccess: () => {
      setActionError(null)
      invalidate()
    },
    onError: fail('Could not issue the purchase order.'),
  })
  const sendMutation = useMutation({
    mutationFn: () => sendPurchaseOrder(id!),
    onSuccess: () => {
      setActionError(null)
      invalidate()
    },
    onError: fail('Could not email the purchase order.'),
  })
  const cancelMutation = useMutation({
    mutationFn: () => cancelPurchaseOrder(id!, 'Cancelled from the purchase order page.'),
    onSuccess: () => {
      setActionError(null)
      invalidate()
    },
    onError: fail('Could not cancel the purchase order.'),
  })
  const closeMutation = useMutation({
    mutationFn: () => closePurchaseOrder(id!, 'All ordered goods received; order closed.'),
    onSuccess: () => {
      setActionError(null)
      invalidate()
    },
    onError: fail('Could not close the purchase order.'),
  })
  const retryMutation = useMutation({
    mutationFn: (communicationId: string) => retryPurchaseOrderCommunication(id!, communicationId),
    onSuccess: () => {
      setActionError(null)
      invalidate()
    },
    onError: fail('Could not retry the email.'),
  })
  const amendMutation = useMutation({
    mutationFn: () =>
      amendPurchaseOrder(id!, {
        reason: amendReason,
        expectedDeliveryDate: amendExpected || null,
        paymentTerms: amendPaymentTerms || null,
        termsAndConditions: amendTerms || null,
        notes: amendNotes || null,
      }),
    onSuccess: () => {
      setActionError(null)
      setShowAmend(false)
      setAmendReason('')
      invalidate()
    },
    onError: fail('Could not amend the purchase order.'),
  })
  const receiptMutation = useMutation({
    mutationFn: () =>
      createGoodsReceipt(id!, {
        receivedDate: receivedDate || null,
        deliveryReference: deliveryReference || null,
        notes: receiptNotes || null,
        lines: Object.entries(receiptDraft)
          .map(([itemId, draft]) => ({
            purchaseOrderItemId: itemId,
            receivedQuantity: Number(draft.received || '0'),
            damagedQuantity: Number(draft.damaged || '0'),
            rejectedQuantity: Number(draft.rejected || '0'),
          }))
          .filter((line) => line.receivedQuantity > 0),
      }),
    onSuccess: () => {
      setActionError(null)
      setReceiptDraft({})
      setDeliveryReference('')
      setReceiptNotes('')
      invalidate()
    },
    onError: fail('Could not record the goods receipt.'),
  })

  const order = query.data
  const canReceive =
    canManage && (order?.status === 'ISSUED' || order?.status === 'PARTIALLY_RECEIVED')
  const draftLines = useMemo(
    () =>
      Object.values(receiptDraft).filter(
        (draft) => Number(draft.received || '0') > 0,
      ).length,
    [receiptDraft],
  )

  if (query.isPending) return <LoadingBlock label="Loading purchase order…" />
  if (query.isError || !order) {
    return (
      <ErrorState
        message={
          query.error instanceof ApiError
            ? query.error.message
            : 'Could not load this purchase order.'
        }
      />
    )
  }

  const openAmend = () => {
    setAmendExpected(order.expectedDeliveryDate ?? '')
    setAmendPaymentTerms(order.paymentTerms ?? '')
    setAmendTerms(order.termsAndConditions ?? '')
    setAmendNotes(order.notes ?? '')
    setAmendReason('')
    setShowAmend(true)
  }

  const updateDraft = (itemId: string, field: keyof ReceiptDraft, value: string) => {
    setReceiptDraft((current) => ({
      ...current,
      [itemId]: {
        received: current[itemId]?.received ?? '',
        damaged: current[itemId]?.damaged ?? '',
        rejected: current[itemId]?.rejected ?? '',
        [field]: value,
      },
    }))
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <p className="text-xs uppercase tracking-wide text-slate-500">Purchase order</p>
          <h1 className="mt-1 flex items-center gap-3 text-2xl font-semibold text-slate-900">
            {order.poNumber}
            <StatusBadge status={order.status} />
          </h1>
          <p className="mt-1 text-sm text-slate-600">
            {order.vendorName} · {order.vendorEmail} · revision {order.revisionNumber}
          </p>
          <p className="text-sm text-slate-600">
            {order.requestNumber} — {order.requestTitle}
          </p>
        </div>

        <div className="flex flex-wrap gap-2">
          {order.status === 'DRAFT' && canManage ? (
            <button
              type="button"
              onClick={() => submitMutation.mutate()}
              disabled={submitMutation.isPending}
              className="rounded-lg bg-sky-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-50"
            >
              {submitMutation.isPending ? 'Submitting…' : 'Submit for approval'}
            </button>
          ) : null}
          {order.status === 'PENDING_APPROVAL' && canApprove ? (
            <button
              type="button"
              onClick={() => approveMutation.mutate()}
              disabled={approveMutation.isPending}
              className="rounded-lg bg-emerald-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-emerald-800 disabled:opacity-50"
            >
              {approveMutation.isPending ? 'Approving…' : 'Approve'}
            </button>
          ) : null}
          {order.status === 'APPROVED' && canManage ? (
            <button
              type="button"
              onClick={() => issueMutation.mutate()}
              disabled={issueMutation.isPending}
              className="rounded-lg bg-sky-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-50"
            >
              {issueMutation.isPending ? 'Issuing…' : 'Issue order'}
            </button>
          ) : null}
          {canManage &&
          ['ISSUED', 'PARTIALLY_RECEIVED', 'FULLY_RECEIVED'].includes(order.status) ? (
            <button
              type="button"
              onClick={() => sendMutation.mutate()}
              disabled={sendMutation.isPending}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-50"
            >
              {sendMutation.isPending ? 'Sending…' : 'Email to vendor'}
            </button>
          ) : null}
          {canManage && AMENDABLE.includes(order.status) ? (
            <button
              type="button"
              onClick={openAmend}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
            >
              Amend
            </button>
          ) : null}
          {order.status === 'FULLY_RECEIVED' && canManage ? (
            <button
              type="button"
              onClick={() => closeMutation.mutate()}
              disabled={closeMutation.isPending}
              className="rounded-lg bg-slate-800 px-3 py-1.5 text-sm font-medium text-white hover:bg-slate-900 disabled:opacity-50"
            >
              {closeMutation.isPending ? 'Closing…' : 'Close order'}
            </button>
          ) : null}
          <button
            type="button"
            onClick={() => void downloadPurchaseOrderPdf(order.id, order.poNumber, order.revisionNumber)}
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
          >
            Download PDF
          </button>
          {canManage && !['CANCELLED', 'FULLY_RECEIVED', 'CLOSED'].includes(order.status) ? (
            <button
              type="button"
              onClick={() => cancelMutation.mutate()}
              disabled={cancelMutation.isPending}
              className="rounded-lg border border-rose-300 bg-white px-3 py-1.5 text-sm font-medium text-rose-700 hover:bg-rose-50 disabled:opacity-50"
            >
              Cancel
            </button>
          ) : null}
        </div>
      </div>

      {actionError ? <ErrorState message={actionError} /> : null}

      {order.status === 'APPROVED' && !canManage ? (
        <p className="text-sm text-slate-600">
          Approved and waiting for a procurement officer or administrator to issue it to the
          vendor.
        </p>
      ) : null}

      <div className="grid gap-4 sm:grid-cols-4">
        <div className="rounded-2xl border border-slate-200 bg-white/80 p-4">
          <p className="text-xs uppercase tracking-wide text-slate-500">Grand total</p>
          <p className="mt-1 text-lg font-semibold text-slate-900">
            {formatMoney(order.grandTotal, order.currencyCode)}
          </p>
        </div>
        <div className="rounded-2xl border border-slate-200 bg-white/80 p-4">
          <p className="text-xs uppercase tracking-wide text-slate-500">Issue date</p>
          <p className="mt-1 text-lg font-semibold text-slate-900">{formatDate(order.issueDate)}</p>
        </div>
        <div className="rounded-2xl border border-slate-200 bg-white/80 p-4">
          <p className="text-xs uppercase tracking-wide text-slate-500">Expected delivery</p>
          <p className="mt-1 text-lg font-semibold text-slate-900">
            {formatDate(order.expectedDeliveryDate)}
          </p>
        </div>
        <div className="rounded-2xl border border-slate-200 bg-white/80 p-4">
          <p className="text-xs uppercase tracking-wide text-slate-500">Approved by</p>
          <p className="mt-1 text-lg font-semibold text-slate-900">
            {order.approvedByName ?? '—'}
          </p>
          <p className="text-xs text-slate-500">
            {order.approvedAtUtc ? formatDateTime(order.approvedAtUtc) : 'Not approved yet'}
          </p>
        </div>
      </div>

      <p className="text-sm text-slate-700">
        Payment terms: {order.paymentTerms ?? 'not stated'} · RFQ{' '}
        <Link to={`/rfqs/${order.rfqId}`} className="text-sky-700 hover:underline">
          {order.rfqNumber}
        </Link>{' '}
        · Created by {order.createdByName}
      </p>
      {order.notes ? <p className="text-sm text-slate-600">Notes: {order.notes}</p> : null}

      <section className="space-y-3">
        <h2 className="text-xl font-semibold text-slate-900">Order lines</h2>
        <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
          <table className="min-w-full divide-y divide-slate-200 text-sm">
            <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
              <tr>
                <th className="px-4 py-3">Description</th>
                <th className="px-4 py-3 text-right">Ordered</th>
                <th className="px-4 py-3 text-right">Unit price</th>
                <th className="px-4 py-3 text-right">Line total</th>
                <th className="px-4 py-3 text-right">Received</th>
                <th className="px-4 py-3 text-right">Remaining</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {order.items.map((item) => (
                <tr key={item.id}>
                  <td className="px-4 py-3 text-slate-900">{item.description}</td>
                  <td className="px-4 py-3 text-right text-slate-700">
                    {item.quantity} {item.unitOfMeasure}
                  </td>
                  <td className="px-4 py-3 text-right text-slate-700">
                    {formatMoney(item.unitPrice, order.currencyCode)}
                  </td>
                  <td className="px-4 py-3 text-right font-medium text-slate-900">
                    {formatMoney(item.lineTotal, order.currencyCode)}
                  </td>
                  <td className="px-4 py-3 text-right text-slate-700">{item.receivedQuantity}</td>
                  <td className="px-4 py-3 text-right text-slate-700">{item.remainingQuantity}</td>
                </tr>
              ))}
            </tbody>
            <tfoot className="bg-slate-50 text-sm">
              <tr>
                <td className="px-4 py-2 text-slate-500" colSpan={3}>
                  Subtotal / tax / discount
                </td>
                <td className="px-4 py-2 text-right text-slate-700">
                  {formatMoney(order.subtotal, order.currencyCode)} ·{' '}
                  {formatMoney(order.taxTotal, order.currencyCode)} ·{' '}
                  {formatMoney(order.discountTotal, order.currencyCode)}
                </td>
                <td className="px-4 py-2 text-right font-semibold text-slate-900" colSpan={2}>
                  {formatMoney(order.grandTotal, order.currencyCode)}
                </td>
              </tr>
            </tfoot>
          </table>
        </div>
      </section>

      {showAmend ? (
        <section className="space-y-3 rounded-2xl border border-amber-200 bg-amber-50/60 p-5">
          <h2 className="text-lg font-semibold text-slate-900">Amend purchase order</h2>
          <p className="text-sm text-slate-600">
            The current version is snapshotted into the revision history. An amendment reason is
            required.
          </p>
          <div className="grid gap-3 sm:grid-cols-2">
            <label className="text-sm">
              <span className="text-slate-600">Expected delivery date</span>
              <input
                type="date"
                className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-1.5"
                value={amendExpected}
                onChange={(event) => setAmendExpected(event.target.value)}
              />
            </label>
            <label className="text-sm">
              <span className="text-slate-600">Payment terms</span>
              <input placeholder="Net 30"
                className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-1.5"
                value={amendPaymentTerms}
                onChange={(event) => setAmendPaymentTerms(event.target.value)}
              />
            </label>
          </div>
          <label className="block text-sm">
            <span className="text-slate-600">Terms and conditions</span>
            <textarea
              rows={3}
              className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-1.5"
              value={amendTerms}
              onChange={(event) => setAmendTerms(event.target.value)}
            />
          </label>
          <label className="block text-sm">
            <span className="text-slate-600">Internal notes</span>
            <textarea
              rows={2}
              className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-1.5"
              value={amendNotes}
              onChange={(event) => setAmendNotes(event.target.value)}
            />
          </label>
          <label className="block text-sm">
            <span className="text-slate-600">Reason for the amendment (required)</span>
            <textarea
              rows={2}
              className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-1.5"
              value={amendReason}
              onChange={(event) => setAmendReason(event.target.value)}
            />
          </label>
          <div className="flex gap-2">
            <button
              type="button"
              onClick={() => amendMutation.mutate()}
              disabled={amendMutation.isPending || amendReason.trim().length < 10}
              className="rounded-lg bg-amber-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-amber-800 disabled:opacity-50"
            >
              {amendMutation.isPending ? 'Recording…' : 'Record amendment'}
            </button>
            <button
              type="button"
              onClick={() => setShowAmend(false)}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm"
            >
              Close
            </button>
          </div>
        </section>
      ) : null}

      <section className="space-y-3">
        <h2 className="text-xl font-semibold text-slate-900">Goods receipts</h2>

        {order.receipts.length === 0 ? (
          <p className="text-sm text-slate-600">No deliveries recorded yet.</p>
        ) : (
          <div className="space-y-3">
            {order.receipts.map((receipt) => (
              <div
                key={receipt.id}
                className="rounded-2xl border border-slate-200 bg-white/80 p-4"
              >
                <div className="flex flex-wrap items-baseline justify-between gap-2">
                  <p className="font-medium text-slate-900">
                    {receipt.receiptNumber} · {formatDate(receipt.receivedDate)}
                  </p>
                  <p className="text-xs text-slate-500">
                    Received by {receipt.receivedByName}
                    {receipt.deliveryReference ? ` · ref ${receipt.deliveryReference}` : ''}
                  </p>
                </div>
                <table className="mt-3 min-w-full text-sm">
                  <thead className="text-left text-xs uppercase tracking-wide text-slate-500">
                    <tr>
                      <th className="py-1">Item</th>
                      <th className="py-1 text-right">Ordered</th>
                      <th className="py-1 text-right">Previously</th>
                      <th className="py-1 text-right">Received</th>
                      <th className="py-1 text-right">Damaged</th>
                      <th className="py-1 text-right">Rejected</th>
                      <th className="py-1 text-right">Accepted</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {receipt.lines.map((line) => (
                      <tr key={line.id}>
                        <td className="py-1.5 text-slate-800">
                          {line.description || 'Order line'}
                        </td>
                        <td className="py-1.5 text-right text-slate-700">{line.orderedQuantity}</td>
                        <td className="py-1.5 text-right text-slate-700">
                          {line.previouslyReceivedQuantity}
                        </td>
                        <td className="py-1.5 text-right text-slate-700">{line.receivedQuantity}</td>
                        <td className="py-1.5 text-right text-slate-700">{line.damagedQuantity}</td>
                        <td className="py-1.5 text-right text-slate-700">{line.rejectedQuantity}</td>
                        <td className="py-1.5 text-right font-medium text-slate-900">
                          {line.acceptedQuantity}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
                {receipt.notes ? (
                  <p className="mt-2 text-xs text-slate-500">Notes: {receipt.notes}</p>
                ) : null}
                <div className="mt-3">
                  <AttachmentsSection
                    ownerType="GOODS_RECEIPT"
                    ownerId={receipt.id}
                    title="Delivery documents"
                    description="Delivery note, packing slip or a photo of the goods as received."
                  />
                </div>
              </div>
            ))}
          </div>
        )}

        {canReceive ? (
          <div className="space-y-3 rounded-2xl border border-slate-200 bg-white/80 p-5">
            <h3 className="text-lg font-semibold text-slate-900">Record a delivery</h3>
            <p className="text-sm text-slate-600">
              Enter what actually arrived. Damaged and rejected units are recorded separately and
              do not count as accepted stock.
            </p>
            <div className="grid gap-3 sm:grid-cols-3">
              <label className="text-sm">
                <span className="text-slate-600">Received date</span>
                <input
                  type="date"
                  className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-1.5"
                  value={receivedDate}
                  onChange={(event) => setReceivedDate(event.target.value)}
                />
              </label>
              <label className="text-sm">
                <span className="text-slate-600">Delivery reference</span>
                <input placeholder="Delivery note or GRN number"
                  className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-1.5"
                  value={deliveryReference}
                  onChange={(event) => setDeliveryReference(event.target.value)}
                />
              </label>
              <label className="text-sm">
                <span className="text-slate-600">Notes</span>
                <input placeholder="e.g. two cartons arrived dented"
                  className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-1.5"
                  value={receiptNotes}
                  onChange={(event) => setReceiptNotes(event.target.value)}
                />
              </label>
            </div>

            <div className="overflow-x-auto">
              <table className="min-w-full text-sm">
                <thead className="text-left text-xs uppercase tracking-wide text-slate-500">
                  <tr>
                    <th className="py-1">Item</th>
                    <th className="py-1 text-right">Remaining</th>
                    <th className="py-1 pl-3">Received</th>
                    <th className="py-1 pl-3">Damaged</th>
                    <th className="py-1 pl-3">Rejected</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {order.items.map((item: PurchaseOrderItem) => (
                    <tr key={item.id}>
                      <td className="py-2 text-slate-800">{item.description}</td>
                      <td className="py-2 text-right text-slate-700">{item.remainingQuantity}</td>
                      <td className="py-2 pl-3">
                        <input placeholder="Received"
                          type="number"
                          min="0"
                          step="any"
                          disabled={item.remainingQuantity <= 0}
                          className="w-24 rounded-lg border border-slate-300 px-2 py-1 disabled:bg-slate-100"
                          value={receiptDraft[item.id]?.received ?? ''}
                          onChange={(event) => updateDraft(item.id, 'received', event.target.value)}
                        />
                      </td>
                      <td className="py-2 pl-3">
                        <input placeholder="Damaged"
                          type="number"
                          min="0"
                          step="any"
                          disabled={item.remainingQuantity <= 0}
                          className="w-24 rounded-lg border border-slate-300 px-2 py-1 disabled:bg-slate-100"
                          value={receiptDraft[item.id]?.damaged ?? ''}
                          onChange={(event) => updateDraft(item.id, 'damaged', event.target.value)}
                        />
                      </td>
                      <td className="py-2 pl-3">
                        <input placeholder="Rejected"
                          type="number"
                          min="0"
                          step="any"
                          disabled={item.remainingQuantity <= 0}
                          className="w-24 rounded-lg border border-slate-300 px-2 py-1 disabled:bg-slate-100"
                          value={receiptDraft[item.id]?.rejected ?? ''}
                          onChange={(event) => updateDraft(item.id, 'rejected', event.target.value)}
                        />
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <button
              type="button"
              disabled={receiptMutation.isPending || draftLines === 0}
              onClick={() => receiptMutation.mutate()}
              className="rounded-lg bg-sky-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-50"
            >
              {receiptMutation.isPending ? 'Recording…' : 'Record goods receipt'}
            </button>
          </div>
        ) : null}
      </section>

      <section className="space-y-3">
        <h2 className="text-xl font-semibold text-slate-900">Revision history</h2>
        {order.revisions.length === 0 ? (
          <p className="text-sm text-slate-600">
            No amendments recorded. The order is still at revision {order.revisionNumber}.
          </p>
        ) : (
          <ul className="space-y-2">
            {order.revisions.map((revision) => (
              <li
                key={revision.id}
                className="rounded-2xl border border-slate-200 bg-white/80 p-4 text-sm"
              >
                <div className="flex flex-wrap items-baseline justify-between gap-2">
                  <p className="font-medium text-slate-900">
                    Superseded revision {revision.revisionNumber}
                  </p>
                  <p className="text-xs text-slate-500">
                    {revision.changedByName} · {formatDateTime(revision.createdAtUtc)}
                  </p>
                </div>
                <p className="mt-1 text-slate-700">{revision.changeSummary}</p>
                <p className="mt-1 text-xs text-slate-500">Reason: {revision.reason}</p>
              </li>
            ))}
          </ul>
        )}
      </section>

      <section className="space-y-3">
        <h2 className="text-xl font-semibold text-slate-900">Email history</h2>
        {order.communications.length === 0 ? (
          <p className="text-sm text-slate-600">The order has not been emailed yet.</p>
        ) : (
          <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">Recipient</th>
                  <th className="px-4 py-3">Subject</th>
                  <th className="px-4 py-3">Mode</th>
                  <th className="px-4 py-3">Status</th>
                  <th className="px-4 py-3">Attempts</th>
                  <th className="px-4 py-3">Sent</th>
                  <th className="px-4 py-3" />
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {order.communications.map((communication) => (
                  <tr key={communication.id}>
                    <td className="px-4 py-3 text-slate-700">{communication.recipient}</td>
                    <td className="px-4 py-3 text-slate-700">{communication.subject}</td>
                    <td className="px-4 py-3 text-slate-700">{communication.mode}</td>
                    <td className="px-4 py-3">
                      <StatusBadge status={communication.status} />
                      {communication.lastError ? (
                        <p className="mt-1 text-xs text-rose-700">{communication.lastError}</p>
                      ) : null}
                    </td>
                    <td className="px-4 py-3 text-slate-700">{communication.attemptCount}</td>
                    <td className="px-4 py-3 text-slate-700">
                      {formatDateTime(communication.sentAtUtc)}
                    </td>
                    <td className="px-4 py-3 text-right">
                      {canManage && communication.status === 'FAILED' ? (
                        <button
                          type="button"
                          onClick={() => retryMutation.mutate(communication.id)}
                          disabled={retryMutation.isPending}
                          className="rounded-lg border border-slate-300 px-2 py-1 text-xs font-medium text-slate-700 hover:bg-slate-50"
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

      <Link to="/purchase-orders" className="text-sm text-sky-700 hover:underline">
        ← All purchase orders
      </Link>
    </div>
  )
}
