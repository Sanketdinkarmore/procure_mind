import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatDate, formatDateTime, formatMoney, humanize } from '../../lib/format'
import { ApprovalTimeline } from '../../components/ApprovalTimeline'
import { AttachmentsSection } from '../../components/AttachmentsSection'
import { ErrorState, LoadingBlock } from '../../components/Feedback'
import { PriorityBadge, StatusBadge } from '../../components/StatusBadge'
import type { ApprovalDecision } from '../../types/procurement'
import { useAuth } from '../auth/AuthContext'
import {
  cancelPurchaseRequest,
  decidePurchaseRequest,
  getApprovalTimeline,
  getPurchaseRequest,
  submitPurchaseRequest,
} from './procurementApi'

const EDITABLE_STATUSES = ['DRAFT', 'CHANGES_REQUESTED']
const CANCELLABLE_STATUSES = ['DRAFT', 'PENDING_APPROVAL', 'CHANGES_REQUESTED']

export function PurchaseRequestDetailPage() {
  const { id } = useParams<{ id: string }>()
  const requestId = id ?? ''
  const { user } = useAuth()
  const queryClient = useQueryClient()

  const [showCancel, setShowCancel] = useState(false)
  const [cancelReason, setCancelReason] = useState('')
  const [comment, setComment] = useState('')
  const [decisionError, setDecisionError] = useState<string | null>(null)

  const requestQuery = useQuery({
    queryKey: ['purchase-request', requestId],
    queryFn: () => getPurchaseRequest(requestId),
    enabled: Boolean(requestId),
  })

  const status = requestQuery.data?.status
  const timelineQuery = useQuery({
    queryKey: ['purchase-request-approvals', requestId],
    queryFn: () => getApprovalTimeline(requestId),
    enabled: Boolean(requestId) && Boolean(status) && !['DRAFT', 'CANCELLED'].includes(status as string),
    retry: false,
  })

  function refresh() {
    void queryClient.invalidateQueries({ queryKey: ['purchase-request', requestId] })
    void queryClient.invalidateQueries({ queryKey: ['purchase-request-approvals', requestId] })
    void queryClient.invalidateQueries({ queryKey: ['purchase-requests'] })
  }

  const submitMutation = useMutation({
    mutationFn: () => submitPurchaseRequest(requestId),
    onSuccess: refresh,
  })

  const cancelMutation = useMutation({
    mutationFn: (reason: string) => cancelPurchaseRequest(requestId, reason),
    onSuccess: () => {
      refresh()
      setShowCancel(false)
      setCancelReason('')
    },
  })

  const decideMutation = useMutation({
    mutationFn: (input: { decision: ApprovalDecision; comments: string }) =>
      decidePurchaseRequest(requestId, input.decision, input.comments),
    onSuccess: () => {
      refresh()
      setComment('')
      setDecisionError(null)
    },
    onError: (error) => {
      setDecisionError(
        error instanceof ApiError ? error.message : 'Could not record the decision.',
      )
    },
  })

  if (requestQuery.isPending) {
    return <LoadingBlock label="Loading purchase request…" />
  }

  if (requestQuery.isError || !requestQuery.data) {
    return (
      <ErrorState
        message={
          requestQuery.error instanceof ApiError
            ? requestQuery.error.message
            : 'Could not load the purchase request.'
        }
      />
    )
  }

  const request = requestQuery.data
  const roles = user?.roles ?? []
  const isAdmin = roles.includes('Admin')
  const isOwner = user?.id === request.requesterId
  const canEdit = EDITABLE_STATUSES.includes(request.status) && (isOwner || isAdmin)
  const canCancel = CANCELLABLE_STATUSES.includes(request.status) && (isOwner || isAdmin)
  const awaitingStep = timelineQuery.data?.steps.find(
    (step) => step.status === 'AwaitingDecision',
  )
  const canDecide =
    request.status === 'PENDING_APPROVAL' &&
    Boolean(awaitingStep) &&
    Boolean(awaitingStep && roles.includes(awaitingStep.requiredRole))

  const actionError = [submitMutation.error, cancelMutation.error].find(
    (error) => error instanceof Error,
  ) as Error | undefined

  function decide(decision: ApprovalDecision) {
    if (decision !== 'Approved' && comment.trim().length === 0) {
      setDecisionError('Add a comment explaining the decision.')
      return
    }
    setDecisionError(null)
    decideMutation.mutate({ decision, comments: comment })
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <Link to="/purchase-requests" className="text-sm text-sky-700 hover:underline">
            ← Back to purchase requests
          </Link>
          <div className="mt-2 flex flex-wrap items-center gap-3">
            <h1 className="text-3xl font-semibold text-slate-900">{request.title}</h1>
            <StatusBadge status={request.status} />
            <PriorityBadge priority={request.priority} />
          </div>
          <p className="mt-1 text-sm text-slate-600">
            {request.requestNumber} · {request.departmentName} · requested by{' '}
            {request.requesterName}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          {canEdit ? (
            <Link
              to={`/purchase-requests/${request.id}/edit`}
              className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
            >
              Edit
            </Link>
          ) : null}
          {canEdit ? (
            <button
              type="button"
              disabled={submitMutation.isPending}
              onClick={() => submitMutation.mutate()}
              className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-60"
            >
              {submitMutation.isPending ? 'Submitting…' : 'Submit for approval'}
            </button>
          ) : null}
          {canCancel ? (
            <button
              type="button"
              onClick={() => setShowCancel((current) => !current)}
              className="rounded-lg border border-rose-200 bg-white px-4 py-2 text-sm font-medium text-rose-700 hover:bg-rose-50"
            >
              Cancel request
            </button>
          ) : null}
        </div>
      </div>

      {actionError ? <ErrorState message={actionError.message} /> : null}

      {showCancel ? (
        <section className="rounded-2xl border border-rose-200 bg-rose-50/70 p-5">
          <h2 className="text-sm font-semibold text-rose-900">Cancel this request?</h2>
          <p className="mt-1 text-sm text-rose-800">
            Cancelling keeps the audit history but stops the approval workflow.
          </p>
          <label className="mt-3 block text-sm font-medium text-rose-900">
            Reason (optional)
            <input placeholder="Optional note recorded in the status history"
              className="mt-1 w-full rounded-lg border border-rose-300 px-3 py-2"
              value={cancelReason}
              onChange={(event) => setCancelReason(event.target.value)}
            />
          </label>
          <div className="mt-3 flex gap-2">
            <button
              type="button"
              disabled={cancelMutation.isPending}
              onClick={() => cancelMutation.mutate(cancelReason)}
              className="rounded-lg bg-rose-700 px-4 py-2 text-sm font-medium text-white hover:bg-rose-800 disabled:opacity-60"
            >
              {cancelMutation.isPending ? 'Cancelling…' : 'Confirm cancellation'}
            </button>
            <button
              type="button"
              onClick={() => setShowCancel(false)}
              className="rounded-lg border border-rose-300 bg-white px-4 py-2 text-sm font-medium text-rose-800"
            >
              Keep request
            </button>
          </div>
        </section>
      ) : null}

      <div className="grid gap-6 lg:grid-cols-3">
        <section className="rounded-2xl border border-slate-200 bg-white/80 p-6 lg:col-span-2">
          <h2 className="text-lg font-medium text-slate-900">Request details</h2>

          <dl className="mt-4 grid gap-4 text-sm sm:grid-cols-2">
            <div>
              <dt className="text-slate-500">Estimated total</dt>
              <dd className="mt-0.5 text-base font-semibold text-slate-900">
                {formatMoney(request.estimatedTotal, request.currencyCode)}
              </dd>
            </div>
            <div>
              <dt className="text-slate-500">Requested delivery date</dt>
              <dd className="mt-0.5 text-slate-800">
                {formatDate(request.requestedDeliveryDate)}
              </dd>
            </div>
            <div>
              <dt className="text-slate-500">Created</dt>
              <dd className="mt-0.5 text-slate-800">{formatDateTime(request.createdAtUtc)}</dd>
            </div>
            <div>
              <dt className="text-slate-500">Submitted</dt>
              <dd className="mt-0.5 text-slate-800">{formatDateTime(request.submittedAtUtc)}</dd>
            </div>
          </dl>

          <div className="mt-6">
            <h3 className="text-sm font-semibold uppercase tracking-wide text-slate-500">
              Business justification
            </h3>
            <p className="mt-1 whitespace-pre-line text-sm text-slate-700">
              {request.businessJustification}
            </p>
          </div>

          {request.description ? (
            <div className="mt-4">
              <h3 className="text-sm font-semibold uppercase tracking-wide text-slate-500">
                Description
              </h3>
              <p className="mt-1 whitespace-pre-line text-sm text-slate-700">
                {request.description}
              </p>
            </div>
          ) : null}
        </section>

        <section className="rounded-2xl border border-slate-200 bg-white/80 p-6">
          <h2 className="text-lg font-medium text-slate-900">Status history</h2>
          <ol className="mt-4 space-y-3 text-sm">
            {request.statusHistory.map((entry, index) => (
              <li key={`${entry.toStatus}-${index}`} className="border-l-2 border-slate-200 pl-3">
                <p className="font-medium text-slate-800">{humanize(entry.toStatus)}</p>
                <p className="text-xs text-slate-500">
                  {entry.changedByName} · {formatDateTime(entry.changedAtUtc)}
                </p>
                {entry.comment ? (
                  <p className="mt-1 text-slate-600">{entry.comment}</p>
                ) : null}
              </li>
            ))}
          </ol>
        </section>
      </div>

      <section className="rounded-2xl border border-slate-200 bg-white/80 p-6">
        <h2 className="text-lg font-medium text-slate-900">Line items</h2>
        <div className="mt-4 overflow-x-auto">
          <table className="min-w-full divide-y divide-slate-200 text-sm">
            <thead className="text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
              <tr>
                <th className="px-3 py-2">Item</th>
                <th className="px-3 py-2">Quantity</th>
                <th className="px-3 py-2">Unit</th>
                <th className="px-3 py-2 text-right">Unit price</th>
                <th className="px-3 py-2 text-right">Line total</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {request.items.map((item) => (
                <tr key={item.id}>
                  <td className="px-3 py-3">
                    <p className="font-medium text-slate-900">{item.itemName}</p>
                    {item.description ? (
                      <p className="text-xs text-slate-500">{item.description}</p>
                    ) : null}
                  </td>
                  <td className="px-3 py-3 text-slate-700">{item.quantity}</td>
                  <td className="px-3 py-3 text-slate-700">{item.unitOfMeasure}</td>
                  <td className="px-3 py-3 text-right text-slate-700">
                    {formatMoney(item.estimatedUnitPrice, request.currencyCode)}
                  </td>
                  <td className="px-3 py-3 text-right font-medium text-slate-900">
                    {formatMoney(item.estimatedLineTotal, request.currencyCode)}
                  </td>
                </tr>
              ))}
            </tbody>
            <tfoot>
              <tr>
                <td colSpan={4} className="px-3 py-3 text-right text-sm text-slate-600">
                  Estimated total
                </td>
                <td className="px-3 py-3 text-right text-base font-semibold text-slate-900">
                  {formatMoney(request.estimatedTotal, request.currencyCode)}
                </td>
              </tr>
            </tfoot>
          </table>
        </div>
      </section>

      <AttachmentsSection
        ownerType="PURCHASE_REQUEST"
        ownerId={request.id}
        title="Supporting documents"
        description="Attach the quote, specification or comparison that justifies this estimate. Requesters and administrators can upload; everyone who can see the request can download."
      />

      {timelineQuery.data ? (
        <ApprovalTimeline
          timeline={timelineQuery.data}
          currencyCode={request.currencyCode}
        />
      ) : null}

      {canDecide ? (
        <section className="rounded-2xl border border-amber-200 bg-amber-50/70 p-6">
          <h2 className="text-lg font-medium text-amber-900">Your decision</h2>
          <p className="mt-1 text-sm text-amber-800">
            Step {awaitingStep?.stepNumber} · {humanize(awaitingStep?.requiredRole ?? '')} approval
          </p>
          <label className="mt-3 block text-sm font-medium text-amber-900">
            Comment
            <textarea
              className="mt-1 min-h-20 w-full rounded-lg border border-amber-300 px-3 py-2"
              value={comment}
              onChange={(event) => setComment(event.target.value)}
              placeholder="Required when rejecting or requesting changes"
            />
          </label>
          {decisionError ? (
            <p className="mt-2 text-sm text-rose-700">{decisionError}</p>
          ) : null}
          <div className="mt-3 flex flex-wrap gap-2">
            <button
              type="button"
              disabled={decideMutation.isPending}
              onClick={() => decide('Approved')}
              className="rounded-lg bg-emerald-700 px-4 py-2 text-sm font-medium text-white hover:bg-emerald-800 disabled:opacity-60"
            >
              Approve
            </button>
            <button
              type="button"
              disabled={decideMutation.isPending}
              onClick={() => decide('ChangesRequested')}
              className="rounded-lg bg-white px-4 py-2 text-sm font-medium text-amber-900 ring-1 ring-amber-300 hover:bg-amber-100 disabled:opacity-60"
            >
              Request changes
            </button>
            <button
              type="button"
              disabled={decideMutation.isPending}
              onClick={() => decide('Rejected')}
              className="rounded-lg bg-rose-700 px-4 py-2 text-sm font-medium text-white hover:bg-rose-800 disabled:opacity-60"
            >
              Reject
            </button>
          </div>
        </section>
      ) : null}
    </div>
  )
}
