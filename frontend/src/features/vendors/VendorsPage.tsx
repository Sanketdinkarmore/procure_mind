import { useEffect, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { useAuth } from '../../features/auth/AuthContext'
import { ApiError } from '../../lib/api'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { StatusBadge } from '../../components/StatusBadge'
import { MANAGE_ROLES, hasAnyRole } from '../../lib/roles'
import { listVendors } from './vendorsApi'

const STATUS_OPTIONS = [
  { value: '', label: 'All statuses' },
  { value: 'ACTIVE', label: 'Active' },
  { value: 'UNDER_REVIEW', label: 'Under review' },
  { value: 'INACTIVE', label: 'Inactive' },
  { value: 'BLOCKED', label: 'Blocked' },
]

export function VendorsPage() {
  const { user } = useAuth()
  const canWrite = hasAnyRole(user?.roles, MANAGE_ROLES)
  const [status, setStatus] = useState('')
  const [search, setSearch] = useState('')
  const [term, setTerm] = useState('')
  const [page, setPage] = useState(1)

  useEffect(() => {
    const handle = window.setTimeout(() => {
      setTerm(search.trim())
      setPage(1)
    }, 300)
    return () => window.clearTimeout(handle)
  }, [search])

  const query = useQuery({
    queryKey: ['vendors', { status, term, page }],
    queryFn: () =>
      listVendors({
        status: status || undefined,
        search: term || undefined,
        page,
        pageSize: 10,
      }),
  })

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-3xl font-semibold text-slate-900">Vendors</h1>
          <p className="mt-1 text-sm text-slate-600">
            Manage suppliers, search by name or code, and track their status.
          </p>
        </div>
        {canWrite ? (
          <Link
            to="/vendors/new"
            className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800"
          >
            New vendor
          </Link>
        ) : null}
      </div>

      <div className="flex flex-wrap gap-3 rounded-2xl border border-slate-200 bg-white/70 p-4">
        <label className="flex-1 text-sm text-slate-700">
          <span className="mb-1 block font-medium">Search</span>
          <input
            className="w-full rounded-lg border border-slate-300 px-3 py-2"
            placeholder="Code, name, contact or email"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
          />
        </label>
        <label className="text-sm text-slate-700">
          <span className="mb-1 block font-medium">Status</span>
          <select
            className="rounded-lg border border-slate-300 bg-white px-3 py-2"
            value={status}
            onChange={(event) => {
              setStatus(event.target.value)
              setPage(1)
            }}
          >
            {STATUS_OPTIONS.map((option) => (
              <option key={option.value} value={option.value}>
                {option.label}
              </option>
            ))}
          </select>
        </label>
      </div>

      {query.isPending ? <LoadingBlock label="Loading vendors…" /> : null}

      {query.isError ? (
        <ErrorState
          message={
            query.error instanceof ApiError
              ? query.error.message
              : 'Could not load vendors.'
          }
        />
      ) : null}

      {query.data && query.data.items.length === 0 ? (
        <EmptyState
          title="No vendors yet"
          description="Add the first supplier to start sourcing."
          action={
            canWrite ? (
              <Link
                to="/vendors/new"
                className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800"
              >
                New vendor
              </Link>
            ) : null
          }
        />
      ) : null}

      {query.data && query.data.items.length > 0 ? (
        <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">Vendor</th>
                  <th className="px-4 py-3">Contact</th>
                  <th className="px-4 py-3">Category</th>
                  <th className="px-4 py-3">Status</th>
                  <th className="px-4 py-3">Country</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {query.data.items.map((vendor) => (
                  <tr key={vendor.id} className="hover:bg-sky-50/60">
                    <td className="px-4 py-3">
                      <Link
                        to={`/vendors/${vendor.id}`}
                        className="font-medium text-slate-900 hover:text-sky-800 hover:underline"
                      >
                        {vendor.legalName}
                      </Link>
                      <p className="text-xs text-slate-500">{vendor.vendorCode}</p>
                    </td>
                    <td className="px-4 py-3 text-slate-700">
                      <p>{vendor.contactPerson}</p>
                      <p className="text-xs text-slate-500">{vendor.email}</p>
                    </td>
                    <td className="px-4 py-3 text-slate-700">{vendor.category ?? '—'}</td>
                    <td className="px-4 py-3">
                      <StatusBadge status={vendor.status} />
                    </td>
                    <td className="px-4 py-3 text-slate-700">{vendor.country}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className="flex flex-wrap items-center justify-between gap-3 border-t border-slate-200 px-4 py-3 text-sm text-slate-600">
            <span>
              Page {query.data.page} of {Math.max(query.data.totalPages, 1)} ·{' '}
              {query.data.totalCount} vendor{query.data.totalCount === 1 ? '' : 's'}
            </span>
            <div className="flex gap-2">
              <button
                type="button"
                className="rounded-lg border border-slate-300 px-3 py-1.5 font-medium text-slate-700 disabled:opacity-50"
                disabled={page <= 1}
                onClick={() => setPage((current) => Math.max(current - 1, 1))}
              >
                Previous
              </button>
              <button
                type="button"
                className="rounded-lg border border-slate-300 px-3 py-1.5 font-medium text-slate-700 disabled:opacity-50"
                disabled={page >= query.data.totalPages}
                onClick={() => setPage((current) => current + 1)}
              >
                Next
              </button>
            </div>
          </div>
        </div>
      ) : null}
    </div>
  )
}