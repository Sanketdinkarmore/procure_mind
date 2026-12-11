import { useEffect, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { ErrorState, LoadingBlock } from '../../components/Feedback'
import { StatusBadge } from '../../components/StatusBadge'
import type { VendorInput, VendorStatus } from '../../types/vendors'
import { createVendor, getVendor, updateVendor } from './vendorsApi'

const STATUSES: VendorStatus[] = ['ACTIVE', 'UNDER_REVIEW', 'INACTIVE', 'BLOCKED']

const inputClass = 'mt-1 w-full rounded-lg border border-slate-300 px-3 py-2'

export function VendorFormPage() {
  const { id } = useParams<{ id: string }>()
  const editing = Boolean(id)
  const navigate = useNavigate()
  const queryClient = useQueryClient()

  const [vendorCode, setVendorCode] = useState('')
  const [legalName, setLegalName] = useState('')
  const [contactPerson, setContactPerson] = useState('')
  const [email, setEmail] = useState('')
  const [phone, setPhone] = useState('')
  const [address, setAddress] = useState('')
  const [country, setCountry] = useState('')
  const [taxIdentifier, setTaxIdentifier] = useState('')
  const [paymentTerms, setPaymentTerms] = useState('')
  const [category, setCategory] = useState('')
  const [status, setStatus] = useState<VendorStatus>('ACTIVE')
  const [notes, setNotes] = useState('')
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [serverError, setServerError] = useState<string | null>(null)

  const existing = useQuery({
    queryKey: ['vendor', id],
    queryFn: () => getVendor(id as string),
    enabled: editing,
  })

  useEffect(() => {
    if (!existing.data) return
    const v = existing.data
    setVendorCode(v.vendorCode)
    setLegalName(v.legalName)
    setContactPerson(v.contactPerson)
    setEmail(v.email)
    setPhone(v.phone ?? '')
    setAddress(v.address ?? '')
    setCountry(v.country)
    setTaxIdentifier(v.taxIdentifier ?? '')
    setPaymentTerms(v.paymentTerms ?? '')
    setCategory(v.category ?? '')
    setStatus(v.status)
    setNotes(v.notes ?? '')
  }, [existing.data])

  const save = useMutation({
    mutationFn: (input: VendorInput) =>
      editing ? updateVendor(id as string, input) : createVendor(input),
    onSuccess: (vendor) => {
      queryClient.removeQueries({ queryKey: ['vendors'] })
      void queryClient.invalidateQueries({ queryKey: ['vendor', vendor.id] })
      navigate(`/vendors/${vendor.id}`)
    },
    onError: (error) => {
      setServerError(error instanceof ApiError ? error.message : 'Could not save the vendor.')
    },
  })

  function validate() {
    const next: Record<string, string> = {}
    if (legalName.trim().length < 2) next.legalName = 'Legal name is required.'
    if (contactPerson.trim().length < 2) next.contactPerson = 'Contact person is required.'
    if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email.trim())) next.email = 'Enter a valid email.'
    if (country.trim().length < 2) next.country = 'Country is required.'
    setErrors(next)
    return Object.keys(next).length === 0
  }

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    setServerError(null)
    if (!validate()) return

    const input: VendorInput = {
      vendorCode: vendorCode.trim() || null,
      legalName: legalName.trim(),
      contactPerson: contactPerson.trim(),
      email: email.trim(),
      phone: phone.trim() || null,
      address: address.trim() || null,
      country: country.trim(),
      taxIdentifier: taxIdentifier.trim() || null,
      paymentTerms: paymentTerms.trim() || null,
      category: category.trim() || null,
      notes: notes.trim() || null,
    }
    if (!editing) input.status = status

    save.mutate(input)
  }

  if (editing && existing.isPending) {
    return <LoadingBlock label="Loading vendor…" />
  }
  if (editing && existing.isError) {
    return (
      <ErrorState
        message={
          existing.error instanceof ApiError
            ? existing.error.message
            : 'Could not load the vendor.'
        }
      />
    )
  }

  return (
    <div className="space-y-6">
      <div>
        <Link to={editing ? `/vendors/${id}` : '/vendors'} className="text-sm text-sky-700 hover:underline">
          ← Back to vendors
        </Link>
        <h1 className="mt-2 text-3xl font-semibold text-slate-900">
          {editing ? 'Edit vendor' : 'New vendor'}
        </h1>
      </div>

      <form onSubmit={onSubmit} className="space-y-6">
        <section className="rounded-2xl border border-slate-200 bg-white/80 p-6">
          <h2 className="text-lg font-medium text-slate-900">Vendor details</h2>
          <div className="mt-4 grid gap-4 md:grid-cols-2">
            <label className="block text-sm font-medium text-slate-700">
              Vendor code (optional, auto-generated)
              <input
                className={inputClass}
                value={vendorCode}
                onChange={(event) => setVendorCode(event.target.value)}
                placeholder="VND-2026-0001"
                disabled={editing}
              />
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Status
              <select
                className={inputClass}
                value={status}
                onChange={(event) => setStatus(event.target.value as VendorStatus)}
                disabled={editing}
              >
                {STATUSES.map((value) => (
                  <option key={value} value={value}>
                    {value.replace('_', ' ')}
                  </option>
                ))}
              </select>
              {editing ? (
                <span className="mt-1 block text-xs text-slate-500">
                  Use the detail page to change status.
                </span>
              ) : null}
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Legal name
              <input placeholder="Acme Supplies Pvt Ltd" className={inputClass} value={legalName} onChange={(event) => setLegalName(event.target.value)} />
              {errors.legalName ? <span className="mt-1 block text-xs text-rose-600">{errors.legalName}</span> : null}
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Contact person
              <input placeholder="Asha Menon" className={inputClass} value={contactPerson} onChange={(event) => setContactPerson(event.target.value)} />
              {errors.contactPerson ? <span className="mt-1 block text-xs text-rose-600">{errors.contactPerson}</span> : null}
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Email
              <input placeholder="sales@acme.example" className={inputClass} value={email} onChange={(event) => setEmail(event.target.value)} />
              {errors.email ? <span className="mt-1 block text-xs text-rose-600">{errors.email}</span> : null}
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Phone
              <input placeholder="+91 98765 43210" className={inputClass} value={phone} onChange={(event) => setPhone(event.target.value)} />
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Country
              <input placeholder="India" className={inputClass} value={country} onChange={(event) => setCountry(event.target.value)} />
              {errors.country ? <span className="mt-1 block text-xs text-rose-600">{errors.country}</span> : null}
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Category
              <input placeholder="IT hardware" className={inputClass} value={category} onChange={(event) => setCategory(event.target.value)} />
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Tax identifier
              <input placeholder="27AABCA1234B1Z5" className={inputClass} value={taxIdentifier} onChange={(event) => setTaxIdentifier(event.target.value)} />
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Payment terms
              <input placeholder="Net 30" className={inputClass} value={paymentTerms} onChange={(event) => setPaymentTerms(event.target.value)} />
            </label>

            <label className="block text-sm font-medium text-slate-700 md:col-span-2">
              Address
              <textarea className={`${inputClass} min-h-20`} value={address} onChange={(event) => setAddress(event.target.value)} />
            </label>

            <label className="block text-sm font-medium text-slate-700 md:col-span-2">
              Notes
              <textarea className={`${inputClass} min-h-20`} value={notes} onChange={(event) => setNotes(event.target.value)} />
            </label>
          </div>
        </section>

        {serverError ? <ErrorState message={serverError} /> : null}

        <div className="flex flex-wrap items-center gap-3">
          <button
            type="submit"
            disabled={save.isPending}
            className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-60"
          >
            {save.isPending ? 'Saving…' : editing ? 'Save changes' : 'Create vendor'}
          </button>
          <Link
            to={editing ? `/vendors/${id}` : '/vendors'}
            className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-sky-50"
          >
            Cancel
          </Link>
          {editing && existing.data ? (
            <span className="text-sm text-slate-500">
              Current status: <StatusBadge status={existing.data.status} />
            </span>
          ) : null}
        </div>
      </form>
    </div>
  )
}