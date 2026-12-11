import { useState, type FormEvent, type ReactNode } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatDate, formatMoney } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { StatusBadge } from '../../components/StatusBadge'
import { useAuth } from '../auth/AuthContext'
import { MANAGE_ROLES, hasAnyRole } from '../../lib/roles'
import {
  getComparison,
  listSelections,
  requestAiRecommendation,
  selectVendor,
} from './comparisonApi'
import { createPurchaseOrder } from '../purchase-orders/purchaseOrdersApi'
import type { ComparisonQuotationColumn, RfqComparison } from '../../types/comparison'

const cardClass = 'rounded-2xl border border-slate-200 bg-white/80'

function valueOrMissing(value: string | number | null, suffix = '') {
  if (value === null || value === '') {
    return <span className="text-amber-700">Not stated</span>
  }

  return (
    <span>
      {value}
      {suffix}
    </span>
  )
}

function quotationLabel(column: ComparisonQuotationColumn | undefined) {
  return column ? `${column.vendorName} (${column.vendorCode})` : 'Unknown vendor'
}

/** The terms every vendor is compared on, rendered as one row each. */
const termRows: { label: string; render: (column: ComparisonQuotationColumn) => ReactNode }[] = [
  { label: 'Delivery', render: (column) => valueOrMissing(column.deliveryDays, ' days') },
  { label: 'Warranty', render: (column) => valueOrMissing(column.warrantyMonths, ' months') },
  { label: 'Payment terms', render: (column) => valueOrMissing(column.paymentTerms) },
  {
    label: 'Expiry',
    render: (column) => (
      <>
        {column.expiryDate ? (
          formatDate(column.expiryDate)
        ) : (
          <span className="text-amber-700">Not stated</span>
        )}
        {column.isExpired ? (
          <span className="ml-1 text-xs font-medium text-rose-700">expired</span>
        ) : null}
      </>
    ),
  },
]

export function VendorComparisonPage() {
  const { rfqId } = useParams<{ rfqId: string }>()
  const queryClient = useQueryClient()
  const { user } = useAuth()
  const [reason, setReason] = useState('')
  const [selectedQuotationId, setSelectedQuotationId] = useState<string | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)
  const navigate = useNavigate()

  const comparisonQuery = useQuery({
    queryKey: ['rfq-comparison', rfqId],
    queryFn: () => getComparison(rfqId!),
    enabled: Boolean(rfqId),
    refetchInterval: (query) => {
      const status = query.state.data?.latestRecommendation?.status
      return status === 'PENDING' || status === 'RUNNING' ? 3000 : false
    },
  })

  const selectionsQuery = useQuery({
    queryKey: ['rfq-selections', rfqId],
    queryFn: () => listSelections(rfqId!),
    enabled: Boolean(rfqId),
  })

  const canWrite = hasAnyRole(user?.roles, MANAGE_ROLES)

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: ['rfq-comparison', rfqId] })
    void queryClient.invalidateQueries({ queryKey: ['rfq-selections', rfqId] })
    void queryClient.invalidateQueries({ queryKey: ['rfq', rfqId] })
  }

  const recommendMutation = useMutation({
    mutationFn: () => requestAiRecommendation(rfqId!),
    onSuccess: () => {
      setActionError(null)
      invalidate()
    },
    onError: (error) =>
      setActionError(
        error instanceof ApiError ? error.message : 'Could not request an AI recommendation.',
      ),
  })

  const selectMutation = useMutation({
    mutationFn: (input: { quotationId: string; decisionReason: string }) =>
      selectVendor(rfqId!, {
        ...input,
        aiRecommendationId: comparison.latestRecommendation?.recommendation
          ? comparison.latestRecommendation.id
          : null,
      }),
    onSuccess: () => {
      setReason('')
      setSelectedQuotationId(null)
      setActionError(null)
      invalidate()
    },
    onError: (error) =>
      setActionError(error instanceof ApiError ? error.message : 'Could not record the selection.'),
  })

  const createPurchaseOrderMutation = useMutation({
    mutationFn: () =>
      createPurchaseOrder({
        rfqId: rfqId!,
        expectedDeliveryDate: null,
        paymentTerms: null,
        termsAndConditions: null,
        notes: null,
      }),
    onSuccess: (order) => navigate(`/purchase-orders/${order.id}`),
    onError: (error) =>
      setActionError(
        error instanceof ApiError ? error.message : 'Could not create the purchase order.',
      ),
  })

  if (comparisonQuery.isPending) return <LoadingBlock label="Loading comparison…" />
  if (comparisonQuery.isError) {
    return (
      <ErrorState
        message={
          comparisonQuery.error instanceof ApiError
            ? comparisonQuery.error.message
            : 'Could not load the comparison.'
        }
      />
    )
  }
  if (!comparisonQuery.data) return null

  const comparison: RfqComparison = comparisonQuery.data
  const recommendation = comparison.latestRecommendation
  const aiQuotationId = recommendation?.recommendation?.quotationId ?? null
  const selection = comparison.selection
  const isClosed = comparison.status === 'CLOSED' || comparison.status === 'CANCELLED'

  function onSubmitSelection(event: FormEvent) {
    event.preventDefault()
    setActionError(null)

    if (!selectedQuotationId) {
      setActionError('Choose a vendor quotation to select.')
      return
    }

    if (reason.trim().length < 10) {
      setActionError('Record a decision explanation of at least 10 characters.')
      return
    }

    selectMutation.mutate({ quotationId: selectedQuotationId, decisionReason: reason.trim() })
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <Link to={`/rfqs/${comparison.rfqId}`} className="text-sm text-sky-700 hover:underline">
            ← Back to RFQ
          </Link>
          <h1 className="mt-1 text-3xl font-semibold text-slate-900">
            Quotation comparison — {comparison.rfqNumber}
          </h1>
          <p className="mt-1 text-sm text-slate-600">
            Deterministic totals in {comparison.currencyCode}. Missing information is shown per
            vendor; amounts are never converted between currencies.
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <StatusBadge status={comparison.status} />
          {canWrite ? (
            <button
              type="button"
              onClick={() => recommendMutation.mutate()}
              disabled={recommendMutation.isPending || comparison.quotations.length === 0}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-50"
            >
              {recommendMutation.isPending
                ? 'Requesting…'
                : recommendation?.status === 'SUCCEEDED'
                  ? 'Run AI recommendation again'
                  : 'Get AI recommendation'}
            </button>
          ) : null}
        </div>
      </div>

      {actionError ? <ErrorState message={actionError} /> : null}

      {comparison.missingInformation.length > 0 ? (
        <section className="rounded-2xl border border-amber-200 bg-amber-50 p-4">
          <h2 className="text-sm font-semibold text-amber-900">Missing information</h2>
          <ul className="mt-2 list-disc space-y-1 pl-5 text-sm text-amber-900">
            {comparison.missingInformation.map((item) => (
              <li key={item}>{item}</li>
            ))}
          </ul>
        </section>
      ) : null}

      {selection ? (
        <section className="rounded-2xl border border-emerald-200 bg-emerald-50 p-4">
          <h2 className="text-sm font-semibold text-emerald-900">Selected vendor</h2>
          <p className="mt-1 text-sm text-emerald-900">
            {selection.vendorName} — chosen by {selection.selectedByName} on{' '}
            {formatDate(selection.selectedAtUtc)}.
          </p>
          <p className="mt-1 text-sm text-emerald-900">
            Reason: {selection.decisionReason}
          </p>
          <button
            type="button"
            onClick={() => createPurchaseOrderMutation.mutate()}
            disabled={createPurchaseOrderMutation.isPending || !canWrite}
            className="mt-3 rounded-lg bg-emerald-700 px-3 py-1.5 text-sm font-medium text-white hover:bg-emerald-800 disabled:opacity-50"
          >
            {createPurchaseOrderMutation.isPending
              ? 'Creating purchase order…'
              : 'Create purchase order'}
          </button>
        </section>
      ) : null}

      {comparison.quotations.length === 0 ? (
        <EmptyState
          title="No quotations to compare"
          description="Record vendor quotations for this RFQ, then return here to compare them."
        />
      ) : (
        <>
          {comparison.deterministicRecommendationQuotationId ? (
            <section className="rounded-2xl border border-sky-200 bg-sky-50 p-4">
              <h2 className="text-sm font-semibold text-sky-900">Deterministic ranking</h2>
              <p className="mt-1 text-sm text-sky-900">
                {comparison.deterministicRecommendationBasis}
              </p>
            </section>
          ) : null}

          <section className={`${cardClass} overflow-hidden`}>
            <div className="overflow-x-auto">
              <table className="min-w-full divide-y divide-slate-200 text-sm">
                <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                  <tr>
                    <th className="sticky left-0 z-10 bg-slate-50 px-4 py-3">Requirement</th>
                    {comparison.quotations.map((column) => (
                      <th key={column.quotationId} className="min-w-56 px-4 py-3 align-top">
                        <span className="block normal-case text-sm font-semibold text-slate-900">
                          {column.vendorName}
                        </span>
                        <span className="block text-xs font-normal text-slate-500">
                          {column.vendorCode}
                          {column.rank > 0 ? ` · rank ${column.rank}` : ''}
                          {column.isCheapest ? ' · lowest total' : ''}
                        </span>
                        <span className="mt-1 flex flex-wrap gap-1">
                          {column.isComparable ? (
                            <span className="rounded-full bg-emerald-100 px-2 py-0.5 text-xs font-medium normal-case text-emerald-800">
                              Comparable
                            </span>
                          ) : (
                            <span className="rounded-full bg-amber-100 px-2 py-0.5 text-xs font-medium normal-case text-amber-900">
                              Needs review
                            </span>
                          )}
                          {column.quotationId === aiQuotationId ? (
                            <span className="rounded-full bg-sky-100 px-2 py-0.5 text-xs font-medium normal-case text-sky-900">
                              AI pick
                            </span>
                          ) : null}
                        </span>
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  <tr>
                    <td className="sticky left-0 z-10 bg-white px-4 py-3 font-medium text-slate-900">
                      Grand total
                    </td>
                    {comparison.quotations.map((column) => (
                      <td key={column.quotationId} className="px-4 py-3 font-semibold text-slate-900">
                        {formatMoney(column.grandTotal, column.currencyCode)}
                      </td>
                    ))}
                  </tr>
                  {termRows.map((term) => (
                    <tr key={term.label}>
                      <td className="sticky left-0 z-10 bg-white px-4 py-3 text-slate-700">
                        {term.label}
                      </td>
                      {comparison.quotations.map((column) => (
                        <td key={column.quotationId} className="px-4 py-3 text-slate-700">
                          {term.render(column)}
                        </td>
                      ))}
                    </tr>
                  ))}

                  {comparison.items.map((row) => (
                    <tr key={row.rfqItemId} className="bg-slate-50/40">
                      <td className="sticky left-0 z-10 bg-slate-50/80 px-4 py-3 text-slate-800">
                        {row.description}
                        <span className="block text-xs text-slate-500">
                          {row.quantity} {row.unitOfMeasure} requested
                        </span>
                      </td>
                      {comparison.quotations.map((column) => {
                        const cell = row.cells.find(
                          (item) => item.quotationId === column.quotationId,
                        )

                        if (!cell || cell.isMissing) {
                          return (
                            <td
                              key={column.quotationId}
                              className="px-4 py-3 text-amber-700"
                            >
                              Not quoted
                            </td>
                          )
                        }

                        return (
                          <td key={column.quotationId} className="px-4 py-3 text-slate-700">
                            {formatMoney(cell.unitPrice ?? 0, column.currencyCode)} ×{' '}
                            {cell.quantity ?? 0}
                            {cell.quantityMismatch ? (
                              <span className="ml-1 block text-xs font-medium text-rose-700">
                                Quantity differs from request
                              </span>
                            ) : null}
                          </td>
                        )
                      })}
                    </tr>
                  ))}

                  {canWrite && !isClosed ? (
                    <tr>
                      <td className="sticky left-0 z-10 bg-white px-4 py-3 text-slate-700">
                        Decision
                      </td>
                      {comparison.quotations.map((column) => (
                        <td key={column.quotationId} className="px-4 py-3">
                          <button
                            type="button"
                            onClick={() =>
                              setSelectedQuotationId(
                                selectedQuotationId === column.quotationId
                                  ? null
                                  : column.quotationId,
                              )
                            }
                            className={`rounded-lg px-3 py-1.5 text-sm font-medium ${
                              selectedQuotationId === column.quotationId
                                ? 'bg-sky-700 text-white'
                                : 'border border-slate-300 bg-white text-slate-700 hover:bg-slate-50'
                            }`}
                          >
                            {selectedQuotationId === column.quotationId
                              ? 'Selected for decision'
                              : selection?.selectedQuotationId === column.quotationId
                                ? 'Reselect'
                                : 'Select'}
                          </button>
                        </td>
                      ))}
                    </tr>
                  ) : null}
                </tbody>
              </table>
            </div>
          </section>

          <section className={`${cardClass} p-4`}>
            <h2 className="text-lg font-semibold text-slate-900">Missing or unclear information</h2>
            {comparison.quotations.every(
              (column) =>
                column.missingInformation.length === 0 && column.warnings.length === 0,
            ) ? (
              <p className="mt-2 text-sm text-slate-600">
                Every quotation states all compared terms and matches the requested items.
              </p>
            ) : (
              <div className="mt-3 grid gap-4 md:grid-cols-2 xl:grid-cols-3">
                {comparison.quotations.map((column) => (
                  <div key={column.quotationId} className="rounded-xl border border-slate-200 p-3">
                    <p className="text-sm font-medium text-slate-900">{column.vendorName}</p>
                    {column.missingInformation.length === 0 &&
                    column.warnings.length === 0 ? (
                      <p className="mt-1 text-xs text-emerald-700">Nothing missing.</p>
                    ) : (
                      <ul className="mt-1 list-disc space-y-1 pl-4 text-xs text-slate-600">
                        {column.missingInformation.map((item) => (
                          <li key={item} className="text-amber-800">
                            {item}
                          </li>
                        ))}
                        {column.warnings.map((item) => (
                          <li key={item} className="text-rose-700">
                            {item}
                          </li>
                        ))}
                      </ul>
                    )}
                  </div>
                ))}
              </div>
            )}
          </section>

          {canWrite && selectedQuotationId && !isClosed ? (
            <section className={`${cardClass} p-4`}>
              <h2 className="text-lg font-semibold text-slate-900">Record vendor selection</h2>
              <p className="mt-1 text-sm text-slate-600">
                Selecting {quotationLabel(
                  comparison.quotations.find(
                    (column) => column.quotationId === selectedQuotationId,
                  ),
                )}. Your explanation is stored with the decision and audited.
              </p>
              <form onSubmit={onSubmitSelection} className="mt-3 space-y-3">
                <label className="block text-sm font-medium text-slate-700">
                  Decision explanation
                  <textarea
                    className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2"
                    rows={3}
                    value={reason}
                    onChange={(event) => setReason(event.target.value)}
                    placeholder="Why this vendor? Mention price, delivery, warranty and any accepted risks."
                  />
                </label>
                <div className="flex flex-wrap gap-2">
                  <button
                    type="submit"
                    disabled={selectMutation.isPending}
                    className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-60"
                  >
                    {selectMutation.isPending ? 'Recording…' : 'Confirm selection'}
                  </button>
                  <button
                    type="button"
                    onClick={() => {
                      setSelectedQuotationId(null)
                      setReason('')
                    }}
                    className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
                  >
                    Cancel
                  </button>
                </div>
              </form>
            </section>
          ) : null}
        </>
      )}

      <section className={`${cardClass} p-4`}>
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h2 className="text-lg font-semibold text-slate-900">AI explanation</h2>
          {recommendation ? <StatusBadge status={recommendation.status} /> : null}
        </div>
        <p className="mt-1 text-xs text-slate-500">
          AI text is advisory. It is generated only from the fact sheet above, cannot add values,
          and never replaces the deterministic totals or your decision.
        </p>

        {!recommendation ? (
          <p className="mt-3 text-sm text-slate-600">
            No AI recommendation has been requested for this RFQ.
          </p>
        ) : null}

        {recommendation && (recommendation.status === 'PENDING' || recommendation.status === 'RUNNING') ? (
          <p className="mt-3 text-sm text-slate-600">
            Generating the explanation… this page refreshes automatically.
          </p>
        ) : null}

        {recommendation?.status === 'FAILED' ? (
          <p className="mt-3 text-sm text-rose-700">
            {recommendation.errorMessage ?? 'The AI comparison failed.'} The comparison and
            selection above are unaffected.
          </p>
        ) : null}

        {recommendation?.status === 'SUCCEEDED' && recommendation.recommendation ? (
          <div className="mt-3 space-y-3">
            <div className="rounded-xl border border-sky-200 bg-sky-50 p-3">
              <p className="text-sm font-medium text-sky-900">
                Suggested: {quotationLabel(
                  comparison.quotations.find(
                    (column) =>
                      column.quotationId === recommendation.recommendation?.quotationId,
                  ),
                )}
              </p>
              <p className="mt-1 text-sm text-sky-900">{recommendation.recommendation.reason}</p>
              <p className="mt-1 text-xs text-sky-800">
                {recommendation.provider} · {recommendation.model} · prompt{' '}
                {recommendation.promptVersion}
              </p>
            </div>

            {recommendation.recommendation.comparisons.map((note) => {
              const column = comparison.quotations.find(
                (item) => item.quotationId === note.quotationId,
              )

              return (
                <div
                  key={note.quotationId}
                  className="rounded-xl border border-slate-200 p-3 text-sm"
                >
                  <p className="font-medium text-slate-900">{column?.vendorName ?? 'Vendor'}</p>
                  {note.advantages.length > 0 ? (
                    <p className="mt-1 text-emerald-800">
                      Advantages: {note.advantages.join('; ')}
                    </p>
                  ) : null}
                  {note.disadvantages.length > 0 ? (
                    <p className="mt-1 text-amber-800">
                      Disadvantages: {note.disadvantages.join('; ')}
                    </p>
                  ) : null}
                  {note.risks.length > 0 ? (
                    <p className="mt-1 text-rose-700">Risks: {note.risks.join('; ')}</p>
                  ) : null}
                </div>
              )
            })}

            {recommendation.recommendation.tradeoffs.length > 0 ? (
              <div className="rounded-xl border border-slate-200 p-3 text-sm text-slate-700">
                <p className="font-medium text-slate-900">Trade-offs</p>
                <ul className="mt-1 list-disc space-y-1 pl-4">
                  {recommendation.recommendation.tradeoffs.map((item) => (
                    <li key={item}>{item}</li>
                  ))}
                </ul>
              </div>
            ) : null}
          </div>
        ) : null}
      </section>

      <section className={`${cardClass} p-4`}>
        <h2 className="text-lg font-semibold text-slate-900">Selection history</h2>
        {selectionsQuery.isPending ? <LoadingBlock label="Loading selections…" /> : null}
        {selectionsQuery.isError ? (
          <ErrorState
            message={
              selectionsQuery.error instanceof ApiError
                ? selectionsQuery.error.message
                : 'Could not load selection history.'
            }
          />
        ) : null}
        {selectionsQuery.data && selectionsQuery.data.length === 0 ? (
          <p className="mt-2 text-sm text-slate-600">No vendor has been selected yet.</p>
        ) : null}
        {selectionsQuery.data && selectionsQuery.data.length > 0 ? (
          <div className="mt-3 overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">Vendor</th>
                  <th className="px-4 py-3">Chosen by</th>
                  <th className="px-4 py-3">When</th>
                  <th className="px-4 py-3">Reason</th>
                  <th className="px-4 py-3">State</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {selectionsQuery.data.map((item) => (
                  <tr key={item.id}>
                    <td className="px-4 py-3 font-medium text-slate-900">{item.vendorName}</td>
                    <td className="px-4 py-3 text-slate-700">{item.selectedByName}</td>
                    <td className="px-4 py-3 text-slate-700">{formatDate(item.selectedAtUtc)}</td>
                    <td className="px-4 py-3 text-slate-700">{item.decisionReason}</td>
                    <td className="px-4 py-3 text-slate-700">
                      {item.supersededAtUtc ? (
                        <span className="text-slate-500">Superseded</span>
                      ) : (
                        <span className="text-emerald-700">Active</span>
                      )}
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
