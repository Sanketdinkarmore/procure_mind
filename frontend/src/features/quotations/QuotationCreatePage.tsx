import { useState } from 'react'
import { useMutation, useQuery } from '@tanstack/react-query'
import { useNavigate, useParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { getRfq } from '../rfqs/rfqsApi'
import { createQuotation } from './quotationsApi'
import type { CreateQuotationItemRequest } from '../../types/quotations'

type ItemRow = {
  description: string
  quantity: string
  unitPrice: string
  taxRate: string
  discount: string
}

export function QuotationCreatePage() {
  const { rfqId } = useParams<{ rfqId: string }>()
  const navigate = useNavigate()

  const rfqQuery = useQuery({
    queryKey: ['rfq', rfqId],
    queryFn: () => getRfq(rfqId!),
    enabled: Boolean(rfqId),
  })

  const [vendorId, setVendorId] = useState('')
  const [quotationNumber, setQuotationNumber] = useState('')
  const [quotationDate, setQuotationDate] = useState(new Date().toISOString().slice(0, 10))
  const [expiryDate, setExpiryDate] = useState('')
  const [deliveryDays, setDeliveryDays] = useState('')
  const [warrantyMonths, setWarrantyMonths] = useState('')
  const [paymentTerms, setPaymentTerms] = useState('')
  const [items, setItems] = useState<ItemRow[]>([
    { description: '', quantity: '1', unitPrice: '0', taxRate: '0', discount: '0' },
  ])
  const [submitError, setSubmitError] = useState<string | null>(null)

  const mutation = useMutation({
    mutationFn: () => {
      const payloadItems: CreateQuotationItemRequest[] = items
        .filter((row) => row.description.trim())
        .map((row) => ({
          description: row.description.trim(),
          quantity: Number(row.quantity) || 0,
          unitPrice: Number(row.unitPrice) || 0,
          taxRate: Number(row.taxRate) || 0,
          discount: Number(row.discount) || 0,
        }))

      return createQuotation(rfqId!, {
        vendorId,
        quotationNumber: quotationNumber.trim() || null,
        quotationDate,
        expiryDate: expiryDate || null,
        currencyCode: rfqQuery.data?.currencyCode ?? null,
        deliveryDays: deliveryDays ? Number(deliveryDays) : null,
        warrantyMonths: warrantyMonths ? Number(warrantyMonths) : null,
        paymentTerms: paymentTerms.trim() || null,
        items: payloadItems,
      })
    },
    onSuccess: (quotation) => {
      void navigate(`/quotations/${quotation.id}`)
    },
    onError: (error) => {
      setSubmitError(error instanceof ApiError ? error.message : 'Could not record quotation.')
    },
  })

  if (rfqQuery.isPending) return <LoadingBlock label="Loading RFQ…" />
  if (rfqQuery.isError)
    return (
      <ErrorState
        message={rfqQuery.error instanceof ApiError ? rfqQuery.error.message : 'Could not load RFQ.'}
      />
    )
  if (!rfqQuery.data) return null

  const rfq = rfqQuery.data

  function updateItem(index: number, field: keyof ItemRow, value: string) {
    setItems((current) =>
      current.map((row, rowIndex) => (rowIndex === index ? { ...row, [field]: value } : row)),
    )
  }

  function addItem() {
    setItems((current) => [
      ...current,
      { description: '', quantity: '1', unitPrice: '0', taxRate: '0', discount: '0' },
    ])
  }

  function removeItem(index: number) {
    setItems((current) => current.filter((_, rowIndex) => rowIndex !== index))
  }

  return (
    <div className="space-y-6">
      <div>
        <button
          type="button"
          onClick={() => void navigate(`/rfqs/${rfqId}`)}
          className="text-sm text-sky-700 hover:underline"
        >
          ← Back to RFQ
        </button>
        <h1 className="mt-1 text-3xl font-semibold text-slate-900">Record quotation</h1>
        <p className="mt-1 text-sm text-slate-600">
          {rfq.rfqNumber} · {rfq.requestTitle}
        </p>
      </div>

      {submitError ? <ErrorState message={submitError} /> : null}

      {rfq.vendors.length === 0 ? (
        <EmptyState title="No vendors invited" description="Invite vendors before recording quotations." />
      ) : (
        <form
          className="space-y-6"
          onSubmit={(event) => {
            event.preventDefault()
            setSubmitError(null)
            mutation.mutate()
          }}
        >
          <div className="grid gap-4 sm:grid-cols-2">
            <label className="block text-sm">
              <span className="mb-1 block font-medium text-slate-700">Vendor</span>
              <select
                className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2"
                value={vendorId}
                onChange={(event) => setVendorId(event.target.value)}
                required
              >
                <option value="">Select vendor…</option>
                {rfq.vendors.map((vendor) => (
                  <option key={vendor.id} value={vendor.vendorId}>
                    {vendor.legalName} ({vendor.vendorCode})
                  </option>
                ))}
              </select>
            </label>

            <label className="block text-sm">
              <span className="mb-1 block font-medium text-slate-700">Quotation number</span>
              <input placeholder="QT-2026-0001 (optional)"
                className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2"
                value={quotationNumber}
                onChange={(event) => setQuotationNumber(event.target.value)}
              />
            </label>

            <label className="block text-sm">
              <span className="mb-1 block font-medium text-slate-700">Quotation date</span>
              <input
                type="date"
                className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2"
                value={quotationDate}
                onChange={(event) => setQuotationDate(event.target.value)}
                required
              />
            </label>

            <label className="block text-sm">
              <span className="mb-1 block font-medium text-slate-700">Expiry date</span>
              <input
                type="date"
                className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2"
                value={expiryDate}
                onChange={(event) => setExpiryDate(event.target.value)}
              />
            </label>

            <label className="block text-sm">
              <span className="mb-1 block font-medium text-slate-700">Delivery days</span>
              <input placeholder="10"
                type="number"
                min={0}
                className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2"
                value={deliveryDays}
                onChange={(event) => setDeliveryDays(event.target.value)}
              />
            </label>

            <label className="block text-sm">
              <span className="mb-1 block font-medium text-slate-700">Warranty months</span>
              <input placeholder="24"
                type="number"
                min={0}
                className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2"
                value={warrantyMonths}
                onChange={(event) => setWarrantyMonths(event.target.value)}
              />
            </label>

            <label className="block text-sm sm:col-span-2">
              <span className="mb-1 block font-medium text-slate-700">Payment terms</span>
              <input placeholder="Net 30"
                className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2"
                value={paymentTerms}
                onChange={(event) => setPaymentTerms(event.target.value)}
              />
            </label>
          </div>

          <div className="space-y-3">
            <div className="flex items-center justify-between">
              <h2 className="text-xl font-semibold text-slate-900">Items</h2>
              <button
                type="button"
                onClick={addItem}
                className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
              >
                Add item
              </button>
            </div>
            <div className="space-y-3">
              {items.map((row, index) => (
                <div
                  key={index}
                  className="grid gap-2 rounded-2xl border border-slate-200 bg-white/80 p-3 sm:grid-cols-5"
                >
                  <input
                    className="rounded-lg border border-slate-300 bg-white px-3 py-2 sm:col-span-2"
                    placeholder="Description"
                    value={row.description}
                    onChange={(event) => updateItem(index, 'description', event.target.value)}
                    required
                  />
                  <input
                    type="number"
                    step="0.001"
                    className="rounded-lg border border-slate-300 bg-white px-3 py-2"
                    placeholder="Qty"
                    value={row.quantity}
                    onChange={(event) => updateItem(index, 'quantity', event.target.value)}
                    required
                  />
                  <input
                    type="number"
                    step="0.01"
                    className="rounded-lg border border-slate-300 bg-white px-3 py-2"
                    placeholder="Unit price"
                    value={row.unitPrice}
                    onChange={(event) => updateItem(index, 'unitPrice', event.target.value)}
                    required
                  />
                  <div className="flex gap-2">
                    <input
                      type="number"
                      step="0.01"
                      className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2"
                      placeholder="Tax %"
                      value={row.taxRate}
                      onChange={(event) => updateItem(index, 'taxRate', event.target.value)}
                    />
                    <button
                      type="button"
                      onClick={() => removeItem(index)}
                      disabled={items.length === 1}
                      className="rounded-lg border border-rose-300 px-2 text-rose-700 hover:bg-rose-50 disabled:opacity-40"
                    >
                      ×
                    </button>
                  </div>
                </div>
              ))}
            </div>
          </div>

          <div className="flex justify-end gap-2">
            <button
              type="button"
              onClick={() => void navigate(`/rfqs/${rfqId}`)}
              className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={mutation.isPending}
              className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-50"
            >
              {mutation.isPending ? 'Saving…' : 'Record quotation'}
            </button>
          </div>
        </form>
      )}
    </div>
  )
}