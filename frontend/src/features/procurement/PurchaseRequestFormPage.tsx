import { useEffect, useMemo, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { formatMoney } from '../../lib/format'
import { ErrorState, LoadingBlock } from '../../components/Feedback'
import type {
  PurchaseRequestInput,
  PurchaseRequestPriority,
} from '../../types/procurement'
import {
  createPurchaseRequest,
  getPurchaseRequest,
  updatePurchaseRequest,
} from './procurementApi'

type FormItem = {
  key: string
  itemName: string
  description: string
  quantity: string
  unitOfMeasure: string
  estimatedUnitPrice: string
}

const PRIORITIES: PurchaseRequestPriority[] = ['LOW', 'NORMAL', 'HIGH', 'URGENT']

function newItem(): FormItem {
  return {
    key: crypto.randomUUID(),
    itemName: '',
    description: '',
    quantity: '1',
    unitOfMeasure: 'Unit',
    estimatedUnitPrice: '',
  }
}

function defaultDeliveryDate() {
  return new Date(Date.now() + 14 * 24 * 60 * 60 * 1000).toISOString().slice(0, 10)
}

const inputClass = 'mt-1 w-full rounded-lg border border-slate-300 px-3 py-2'

export function PurchaseRequestFormPage() {
  const { id } = useParams<{ id: string }>()
  const editing = Boolean(id)
  const navigate = useNavigate()
  const queryClient = useQueryClient()

  const [title, setTitle] = useState('')
  const [description, setDescription] = useState('')
  const [justification, setJustification] = useState('')
  const [priority, setPriority] = useState<PurchaseRequestPriority>('NORMAL')
  const [currencyCode, setCurrencyCode] = useState('INR')
  const [deliveryDate, setDeliveryDate] = useState(defaultDeliveryDate)
  const [items, setItems] = useState<FormItem[]>([newItem()])
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [serverError, setServerError] = useState<string | null>(null)

  const existing = useQuery({
    queryKey: ['purchase-request', id],
    queryFn: () => getPurchaseRequest(id as string),
    enabled: editing,
  })

  useEffect(() => {
    if (!existing.data) return
    const request = existing.data
    setTitle(request.title)
    setDescription(request.description ?? '')
    setJustification(request.businessJustification)
    setPriority(request.priority)
    setCurrencyCode(request.currencyCode)
    setDeliveryDate(request.requestedDeliveryDate)
    setItems(
      request.items.map((item) => ({
        key: item.id,
        itemName: item.itemName,
        description: item.description ?? '',
        quantity: String(item.quantity),
        unitOfMeasure: item.unitOfMeasure,
        estimatedUnitPrice: String(item.estimatedUnitPrice),
      })),
    )
  }, [existing.data])

  const total = useMemo(
    () =>
      items.reduce((sum, item) => {
        const quantity = Number(item.quantity) || 0
        const price = Number(item.estimatedUnitPrice) || 0
        return sum + quantity * price
      }, 0),
    [items],
  )

  const save = useMutation({
    mutationFn: (input: PurchaseRequestInput) =>
      editing ? updatePurchaseRequest(id as string, input) : createPurchaseRequest(input),
    onSuccess: (request) => {
      queryClient.removeQueries({ queryKey: ['purchase-requests'] })
      void queryClient.invalidateQueries({ queryKey: ['purchase-request', request.id] })
      navigate(`/purchase-requests/${request.id}`)
    },
    onError: (error) => {
      setServerError(error instanceof ApiError ? error.message : 'Could not save the request.')
    },
  })

  function updateItem(key: string, patch: Partial<FormItem>) {
    setItems((current) =>
      current.map((item) => (item.key === key ? { ...item, ...patch } : item)),
    )
  }

  function validate() {
    const next: Record<string, string> = {}
    if (title.trim().length < 5) next.title = 'Title must be at least 5 characters.'
    if (justification.trim().length < 10)
      next.justification = 'Explain the business need (10+ characters).'
    if (currencyCode.trim().length !== 3) next.currencyCode = 'Use a 3-letter currency code.'
    if (!deliveryDate) next.deliveryDate = 'Choose a requested delivery date.'
    if (items.length === 0) next.items = 'Add at least one line item.'

    items.forEach((item, index) => {
      if (!item.itemName.trim()) next[`item-${index}-name`] = 'Item name is required.'
      if (!(Number(item.quantity) > 0)) next[`item-${index}-quantity`] = 'Quantity must be > 0.'
      if (Number(item.estimatedUnitPrice) < 0)
        next[`item-${index}-price`] = 'Unit price cannot be negative.'
      if (!item.unitOfMeasure.trim()) next[`item-${index}-uom`] = 'Unit is required.'
    })

    setErrors(next)
    return Object.keys(next).length === 0
  }

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    setServerError(null)
    if (!validate()) return

    save.mutate({
      title: title.trim(),
      description: description.trim() || null,
      businessJustification: justification.trim(),
      priority,
      currencyCode: currencyCode.trim().toUpperCase(),
      requestedDeliveryDate: deliveryDate,
      items: items.map((item) => ({
        itemName: item.itemName.trim(),
        description: item.description.trim() || null,
        quantity: Number(item.quantity),
        unitOfMeasure: item.unitOfMeasure.trim(),
        estimatedUnitPrice: Number(item.estimatedUnitPrice),
        specificationsJson: null,
      })),
    })
  }

  if (editing && existing.isPending) {
    return <LoadingBlock label="Loading purchase request…" />
  }

  if (editing && existing.isError) {
    return (
      <ErrorState
        message={
          existing.error instanceof ApiError
            ? existing.error.message
            : 'Could not load the purchase request.'
        }
      />
    )
  }

  return (
    <div className="space-y-6">
      <div>
        <Link to={editing ? `/purchase-requests/${id}` : '/purchase-requests'} className="text-sm text-sky-700 hover:underline">
          ← Back to purchase requests
        </Link>
        <h1 className="mt-2 text-3xl font-semibold text-slate-900">
          {editing ? 'Edit purchase request' : 'New purchase request'}
        </h1>
        <p className="mt-1 text-sm text-slate-600">
          Drafts can be edited until they are submitted for approval.
        </p>
      </div>

      <form onSubmit={onSubmit} className="space-y-6">
        <section className="rounded-2xl border border-slate-200 bg-white/80 p-6">
          <h2 className="text-lg font-medium text-slate-900">Request details</h2>

          <div className="mt-4 grid gap-4 md:grid-cols-2">
            <label className="block text-sm font-medium text-slate-700 md:col-span-2">
              Title
              <input
                className={inputClass}
                value={title}
                onChange={(event) => setTitle(event.target.value)}
                placeholder="10 monitors for the design team"
              />
              {errors.title ? <span className="mt-1 block text-xs text-rose-600">{errors.title}</span> : null}
            </label>

            <label className="block text-sm font-medium text-slate-700 md:col-span-2">
              Business justification
              <textarea
                className={`${inputClass} min-h-24`}
                value={justification}
                onChange={(event) => setJustification(event.target.value)}
                placeholder="Why is this purchase needed?"
              />
              {errors.justification ? (
                <span className="mt-1 block text-xs text-rose-600">{errors.justification}</span>
              ) : null}
            </label>

            <label className="block text-sm font-medium text-slate-700 md:col-span-2">
              Description (optional)
              <textarea
                className={`${inputClass} min-h-20`}
                value={description}
                onChange={(event) => setDescription(event.target.value)}
              />
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Priority
              <select
                className={inputClass}
                value={priority}
                onChange={(event) => setPriority(event.target.value as PurchaseRequestPriority)}
              >
                {PRIORITIES.map((value) => (
                  <option key={value} value={value}>
                    {value.charAt(0) + value.slice(1).toLowerCase()}
                  </option>
                ))}
              </select>
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Currency
              <input placeholder="INR"
                className={inputClass}
                value={currencyCode}
                maxLength={3}
                onChange={(event) => setCurrencyCode(event.target.value.toUpperCase())}
              />
              {errors.currencyCode ? (
                <span className="mt-1 block text-xs text-rose-600">{errors.currencyCode}</span>
              ) : null}
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Requested delivery date
              <input
                type="date"
                className={inputClass}
                min={new Date().toISOString().slice(0, 10)}
                value={deliveryDate}
                onChange={(event) => setDeliveryDate(event.target.value)}
              />
              {errors.deliveryDate ? (
                <span className="mt-1 block text-xs text-rose-600">{errors.deliveryDate}</span>
              ) : null}
            </label>
          </div>
        </section>

        <section className="rounded-2xl border border-slate-200 bg-white/80 p-6">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <h2 className="text-lg font-medium text-slate-900">Line items</h2>
            <button
              type="button"
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
              onClick={() => setItems((current) => [...current, newItem()])}
            >
              Add item
            </button>
          </div>

          {errors.items ? <p className="mt-2 text-xs text-rose-600">{errors.items}</p> : null}

          <div className="mt-4 space-y-4">
            {items.map((item, index) => {
              const lineTotal =
                (Number(item.quantity) || 0) * (Number(item.estimatedUnitPrice) || 0)

              return (
                <div key={item.key} className="rounded-xl border border-slate-200 bg-slate-50/60 p-4">
                  <div className="grid gap-3 md:grid-cols-12">
                    <label className="block text-sm font-medium text-slate-700 md:col-span-5">
                      Item name
                      <input placeholder="Dell Latitude 5450"
                        className={inputClass}
                        value={item.itemName}
                        onChange={(event) => updateItem(item.key, { itemName: event.target.value })}
                      />
                      {errors[`item-${index}-name`] ? (
                        <span className="mt-1 block text-xs text-rose-600">
                          {errors[`item-${index}-name`]}
                        </span>
                      ) : null}
                    </label>

                    <label className="block text-sm font-medium text-slate-700 md:col-span-2">
                      Quantity
                      <input placeholder="5"
                        type="number"
                        min="0"
                        step="0.001"
                        className={inputClass}
                        value={item.quantity}
                        onChange={(event) => updateItem(item.key, { quantity: event.target.value })}
                      />
                      {errors[`item-${index}-quantity`] ? (
                        <span className="mt-1 block text-xs text-rose-600">
                          {errors[`item-${index}-quantity`]}
                        </span>
                      ) : null}
                    </label>

                    <label className="block text-sm font-medium text-slate-700 md:col-span-2">
                      Unit
                      <input placeholder="units"
                        className={inputClass}
                        value={item.unitOfMeasure}
                        onChange={(event) =>
                          updateItem(item.key, { unitOfMeasure: event.target.value })
                        }
                      />
                      {errors[`item-${index}-uom`] ? (
                        <span className="mt-1 block text-xs text-rose-600">
                          {errors[`item-${index}-uom`]}
                        </span>
                      ) : null}
                    </label>

                    <label className="block text-sm font-medium text-slate-700 md:col-span-3">
                      Unit price
                      <input placeholder="75000"
                        type="number"
                        min="0"
                        step="0.01"
                        className={inputClass}
                        value={item.estimatedUnitPrice}
                        onChange={(event) =>
                          updateItem(item.key, { estimatedUnitPrice: event.target.value })
                        }
                      />
                      {errors[`item-${index}-price`] ? (
                        <span className="mt-1 block text-xs text-rose-600">
                          {errors[`item-${index}-price`]}
                        </span>
                      ) : null}
                    </label>

                    <label className="block text-sm font-medium text-slate-700 md:col-span-12">
                      Description (optional)
                      <input placeholder="16 GB RAM, 512 GB SSD, 3-year warranty"
                        className={inputClass}
                        value={item.description}
                        onChange={(event) =>
                          updateItem(item.key, { description: event.target.value })
                        }
                      />
                    </label>
                  </div>

                  <div className="mt-3 flex items-center justify-between text-sm text-slate-600">
                    <span>Line total: {formatMoney(lineTotal, currencyCode || 'INR')}</span>
                    <button
                      type="button"
                      className="text-sm font-medium text-rose-600 hover:underline disabled:opacity-40"
                      disabled={items.length === 1}
                      onClick={() =>
                        setItems((current) => current.filter((entry) => entry.key !== item.key))
                      }
                    >
                      Remove
                    </button>
                  </div>
                </div>
              )
            })}
          </div>

          <div className="mt-4 flex justify-end border-t border-slate-200 pt-4 text-base font-semibold text-slate-900">
            Estimated total: {formatMoney(total, currencyCode || 'INR')}
          </div>
        </section>

        {serverError ? <ErrorState message={serverError} /> : null}

        <div className="flex flex-wrap items-center gap-3">
          <button
            type="submit"
            disabled={save.isPending}
            className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-60"
          >
            {save.isPending ? 'Saving…' : editing ? 'Save changes' : 'Create draft'}
          </button>
          <Link
            to={editing ? `/purchase-requests/${id}` : '/purchase-requests'}
            className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
          >
            Cancel
          </Link>
        </div>
      </form>
    </div>
  )
}
