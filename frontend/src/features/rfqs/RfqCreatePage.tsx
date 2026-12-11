import { useEffect, useMemo, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatDate, formatMoney } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { listPurchaseRequests } from '../procurement/procurementApi'
import { listVendors } from '../vendors/vendorsApi'
import { createRfq } from './rfqsApi'

export function RfqCreatePage() {
  const navigate = useNavigate()
  const queryClient = useQueryClient()

  const [purchaseRequestId, setPurchaseRequestId] = useState('')
  const [closingDate, setClosingDate] = useState('')
  const [description, setDescription] = useState('')
  const [selectedVendors, setSelectedVendors] = useState<string[]>([])

  const requestsQuery = useQuery({
    queryKey: ['approved-requests'],
    queryFn: () => listPurchaseRequests({ status: 'APPROVED', page: 1, pageSize: 50 }),
  })

  const vendorsQuery = useQuery({
    queryKey: ['vendors-for-rfq'],
    queryFn: () => listVendors({ status: 'ACTIVE', page: 1, pageSize: 100 }),
  })

  const selectedRequest = useMemo(
    () => requestsQuery.data?.items.find((item) => item.id === purchaseRequestId),
    [requestsQuery.data, purchaseRequestId],
  )

  useEffect(() => {
    if (!purchaseRequestId && requestsQuery.data?.items.length) {
      setPurchaseRequestId(requestsQuery.data.items[0].id)
    }
  }, [purchaseRequestId, requestsQuery.data])

  const mutation = useMutation({
    mutationFn: () =>
      createRfq({
        purchaseRequestId,
        closingDate: closingDate || null,
        description: description.trim() || null,
        vendorIds: selectedVendors,
      }),
    onSuccess: (rfq) => {
      void queryClient.invalidateQueries({ queryKey: ['rfqs'] })
      navigate(`/rfqs/${rfq.id}`)
    },
  })

  const canSubmit = Boolean(purchaseRequestId) && selectedVendors.length > 0

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-semibold text-slate-900">New RFQ</h1>
        <p className="mt-1 text-sm text-slate-600">
          Create a request for quotation from an approved purchase request.
        </p>
      </div>

      {requestsQuery.isPending ? <LoadingBlock label="Loading approved requests…" /> : null}
      {requestsQuery.isError ? (
        <ErrorState message="Could not load approved requests." />
      ) : null}

      {requestsQuery.data && requestsQuery.data.items.length === 0 ? (
        <EmptyState
          title="No approved requests"
          description="Approve a purchase request before creating an RFQ."
        />
      ) : null}

      {requestsQuery.data && requestsQuery.data.items.length > 0 ? (
        <form
          className="space-y-6 rounded-2xl border border-slate-200 bg-white/80 p-6"
          onSubmit={(event) => {
            event.preventDefault()
            if (canSubmit) mutation.mutate()
          }}
        >
          <label className="block text-sm text-slate-700">
            <span className="mb-1 block font-medium">Approved request</span>
            <select
              className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2"
              value={purchaseRequestId}
              onChange={(event) => setPurchaseRequestId(event.target.value)}
            >
              {requestsQuery.data.items.map((request) => (
                <option key={request.id} value={request.id}>
                  {request.requestNumber} — {request.title} ({formatMoney(request.estimatedTotal, request.currencyCode)})
                </option>
              ))}
            </select>
          </label>

          {selectedRequest ? (
            <p className="text-xs text-slate-500">
              Department: {selectedRequest.departmentName} · Needed by {formatDate(selectedRequest.requestedDeliveryDate)}
            </p>
          ) : null}

          <div className="grid gap-4 sm:grid-cols-2">
            <label className="block text-sm text-slate-700">
              <span className="mb-1 block font-medium">Closing date</span>
              <input
                type="date"
                className="w-full rounded-lg border border-slate-300 px-3 py-2"
                value={closingDate}
                onChange={(event) => setClosingDate(event.target.value)}
              />
            </label>
            <label className="block text-sm text-slate-700">
              <span className="mb-1 block font-medium">Description (optional)</span>
              <input placeholder="Scope, delivery location and evaluation criteria"
                className="w-full rounded-lg border border-slate-300 px-3 py-2"
                value={description}
                onChange={(event) => setDescription(event.target.value)}
              />
            </label>
          </div>

          <div>
            <p className="mb-2 text-sm font-medium text-slate-700">Invite vendors</p>
            {vendorsQuery.isPending ? <LoadingBlock label="Loading vendors…" /> : null}
            {vendorsQuery.isError ? <ErrorState message="Could not load vendors." /> : null}
            <div className="grid gap-2 sm:grid-cols-2">
              {(vendorsQuery.data?.items ?? []).map((vendor) => {
                const checked = selectedVendors.includes(vendor.id)
                return (
                  <label
                    key={vendor.id}
                    className="flex items-center gap-2 rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm"
                  >
                    <input
                      type="checkbox"
                      checked={checked}
                      onChange={() =>
                        setSelectedVendors((current) =>
                          checked
                            ? current.filter((id) => id !== vendor.id)
                            : [...current, vendor.id],
                        )
                      }
                    />
                    <span>
                      {vendor.legalName}{' '}
                      <span className="text-xs text-slate-500">({vendor.vendorCode})</span>
                    </span>
                  </label>
                )
              })}
            </div>
            {selectedVendors.length === 0 ? (
              <p className="mt-2 text-xs text-amber-700">Select at least one vendor.</p>
            ) : null}
          </div>

          {mutation.isError ? (
            <ErrorState
              message={
                mutation.error instanceof ApiError
                  ? mutation.error.message
                  : 'Could not create RFQ.'
              }
            />
          ) : null}

          <div className="flex justify-end gap-3">
            <button
              type="submit"
              disabled={!canSubmit || mutation.isPending}
              className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-50"
            >
              {mutation.isPending ? 'Creating…' : 'Create RFQ'}
            </button>
          </div>
        </form>
      ) : null}
    </div>
  )
}