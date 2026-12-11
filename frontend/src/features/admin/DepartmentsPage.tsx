import { Fragment, useMemo, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '../../lib/api'
import { formatDate } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { createDepartment, listDepartments, updateDepartment } from './departmentsApi'
import { listUsers } from './usersApi'
import type { Department } from '../../types/users'

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 focus:border-sky-500 focus:outline-none focus:ring-2 focus:ring-sky-500/30'

export function DepartmentsPage() {
  const queryClient = useQueryClient()

  const departmentsQuery = useQuery({ queryKey: ['departments'], queryFn: listDepartments })
  const usersQuery = useQuery({ queryKey: ['users'], queryFn: listUsers })

  const userNames = useMemo(
    () =>
      new Map(
        (usersQuery.data ?? []).map((user) => [
          user.id,
          `${user.firstName} ${user.lastName}`.trim() || user.email,
        ]),
      ),
    [usersQuery.data],
  )

  const [showForm, setShowForm] = useState(false)
  const [name, setName] = useState('')
  const [code, setCode] = useState('')
  const [managerUserId, setManagerUserId] = useState('')
  const [formError, setFormError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)

  const [editingId, setEditingId] = useState<string | null>(null)
  const [editName, setEditName] = useState('')
  const [editCode, setEditCode] = useState('')
  const [editManagerUserId, setEditManagerUserId] = useState('')
  const [editIsActive, setEditIsActive] = useState(true)
  const [editError, setEditError] = useState<string | null>(null)

  const create = useMutation({
    mutationFn: createDepartment,
    onSuccess: (created) => {
      setNotice(`Created ${created.name}.`)
      setActionError(null)
      setName('')
      setCode('')
      setManagerUserId('')
      setFormError(null)
      setShowForm(false)
      void queryClient.invalidateQueries({ queryKey: ['departments'] })
    },
    onError: (error) => {
      setFormError(error instanceof ApiError ? error.message : 'Could not create the department.')
    },
  })

  const saveEdits = useMutation({
    mutationFn: (department: Department) =>
      updateDepartment(department.id, {
        name: editName.trim(),
        code: editCode.trim(),
        managerUserId: editManagerUserId || null,
        isActive: editIsActive,
      }),
    onSuccess: (updated) => {
      setNotice(`Saved changes to ${updated.name}.`)
      setActionError(null)
      setEditingId(null)
      setEditError(null)
      void queryClient.invalidateQueries({ queryKey: ['departments'] })
    },
    onError: (error) => {
      setEditError(error instanceof ApiError ? error.message : 'Could not save the department.')
    },
  })

  function onCreate(event: FormEvent) {
    event.preventDefault()
    setFormError(null)

    if (!name.trim()) {
      setFormError('Department name is required.')
      return
    }

    if (!code.trim()) {
      setFormError('Department code is required.')
      return
    }

    create.mutate({
      name: name.trim(),
      code: code.trim(),
      managerUserId: managerUserId || null,
    })
  }

  function startEditing(department: Department) {
    setEditingId(department.id)
    setEditName(department.name)
    setEditCode(department.code)
    setEditManagerUserId(department.managerUserId ?? '')
    setEditIsActive(department.isActive)
    setEditError(null)
    setActionError(null)
  }

  function onSave(event: FormEvent, department: Department) {
    event.preventDefault()
    setEditError(null)

    if (!editName.trim() || !editCode.trim()) {
      setEditError('Name and code are required.')
      return
    }

    saveEdits.mutate(department)
  }

  if (departmentsQuery.isPending) {
    return <LoadingBlock label="Loading departments…" />
  }

  if (departmentsQuery.isError) {
    return (
      <ErrorState
        message={
          departmentsQuery.error instanceof ApiError
            ? departmentsQuery.error.message
            : 'Could not load departments.'
        }
      />
    )
  }

  const departments = departmentsQuery.data ?? []

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1 className="text-3xl font-semibold text-slate-900">Departments</h1>
          <p className="mt-1 text-sm text-slate-600">
            Departments group requesters and managers. Deactivating a department keeps its history
            but removes it from new-account and request pickers.
          </p>
        </div>
        <button
          type="button"
          onClick={() => {
            setShowForm((open) => !open)
            setFormError(null)
            setNotice(null)
          }}
          className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 focus:outline-none focus:ring-2 focus:ring-sky-500/40"
        >
          {showForm ? 'Close form' : 'New department'}
        </button>
      </div>

      {notice ? (
        <div
          role="status"
          className="rounded-2xl border border-emerald-200 bg-emerald-50 p-4 text-sm text-emerald-800"
        >
          {notice}
        </div>
      ) : null}

      {showForm ? (
        <form onSubmit={onCreate} className="rounded-2xl border border-slate-200 bg-white/80 p-6">
          <h2 className="text-lg font-medium text-slate-900">New department</h2>
          <div className="mt-4 grid gap-4 md:grid-cols-3">
            <label className="block text-sm font-medium text-slate-700">
              Name
              <input
                className={inputClass}
                value={name}
                onChange={(event) => setName(event.target.value)}
                placeholder="Engineering"
              />
            </label>
            <label className="block text-sm font-medium text-slate-700">
              Code
              <input
                className={inputClass}
                value={code}
                onChange={(event) => setCode(event.target.value)}
                placeholder="ENG"
              />
            </label>
            <label className="block text-sm font-medium text-slate-700">
              Manager
              <select
                className={inputClass}
                value={managerUserId}
                onChange={(event) => setManagerUserId(event.target.value)}
              >
                <option value="">No manager assigned</option>
                {(usersQuery.data ?? []).map((user) => (
                  <option key={user.id} value={user.id}>
                    {userNames.get(user.id) ?? user.email}
                  </option>
                ))}
              </select>
            </label>
          </div>

          {formError ? (
            <div className="mt-4" role="alert">
              <ErrorState message={formError} />
            </div>
          ) : null}

          <div className="mt-5 flex flex-wrap items-center gap-3">
            <button
              type="submit"
              disabled={create.isPending}
              className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-60"
            >
              {create.isPending ? 'Creating…' : 'Create department'}
            </button>
            <button
              type="button"
              onClick={() => setShowForm(false)}
              className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
            >
              Cancel
            </button>
          </div>
        </form>
      ) : null}

      {actionError ? (
        <div role="alert">
          <ErrorState message={actionError} />
        </div>
      ) : null}

      {departments.length === 0 ? (
        <EmptyState
          title="No departments yet"
          description="Create a department before adding requesters to it."
        />
      ) : (
        <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">Department</th>
                  <th className="px-4 py-3">Code</th>
                  <th className="px-4 py-3">Manager</th>
                  <th className="px-4 py-3">Status</th>
                  <th className="px-4 py-3">Created</th>
                  <th className="px-4 py-3 text-right">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {departments.map((department) => {
                  const isEditing = editingId === department.id

                  return (
                    <Fragment key={department.id}>
                      <tr className={isEditing ? 'bg-sky-50/70' : 'hover:bg-sky-50/60'}>
                        <td className="px-4 py-3 font-medium text-slate-900">{department.name}</td>
                        <td className="px-4 py-3 text-slate-700">{department.code}</td>
                        <td className="px-4 py-3 text-slate-700">
                          {department.managerUserId
                            ? userNames.get(department.managerUserId) ?? 'Unknown user'
                            : '—'}
                        </td>
                        <td className="px-4 py-3">
                          <span
                            className={
                              department.isActive
                                ? 'rounded-full bg-emerald-100 px-2 py-0.5 text-xs font-medium text-emerald-800'
                                : 'rounded-full bg-slate-200 px-2 py-0.5 text-xs font-medium text-slate-700'
                            }
                          >
                            {department.isActive ? 'Active' : 'Inactive'}
                          </span>
                        </td>
                        <td className="px-4 py-3 text-slate-700">
                          {formatDate(department.createdAtUtc)}
                        </td>
                        <td className="px-4 py-3 text-right">
                          <button
                            type="button"
                            onClick={() =>
                              isEditing ? setEditingId(null) : startEditing(department)
                            }
                            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
                          >
                            {isEditing ? 'Close' : 'Edit'}
                          </button>
                        </td>
                      </tr>

                      {isEditing ? (
                        <tr>
                          <td colSpan={6} className="bg-sky-50/40 px-4 py-5">
                            <form onSubmit={(event) => onSave(event, department)}>
                              <div className="grid gap-4 md:grid-cols-4">
                                <label className="block text-sm font-medium text-slate-700">
                                  Name
                                  <input placeholder="Engineering"
                                    className={inputClass}
                                    value={editName}
                                    onChange={(event) => setEditName(event.target.value)}
                                  />
                                </label>
                                <label className="block text-sm font-medium text-slate-700">
                                  Code
                                  <input placeholder="ENG"
                                    className={inputClass}
                                    value={editCode}
                                    onChange={(event) => setEditCode(event.target.value)}
                                  />
                                </label>
                                <label className="block text-sm font-medium text-slate-700">
                                  Manager
                                  <select
                                    className={inputClass}
                                    value={editManagerUserId}
                                    onChange={(event) => setEditManagerUserId(event.target.value)}
                                  >
                                    <option value="">No manager assigned</option>
                                    {(usersQuery.data ?? []).map((user) => (
                                      <option key={user.id} value={user.id}>
                                        {userNames.get(user.id) ?? user.email}
                                      </option>
                                    ))}
                                  </select>
                                </label>
                                <label className="flex items-center gap-2 self-end pb-2 text-sm font-medium text-slate-700">
                                  <input
                                    type="checkbox"
                                    className="h-4 w-4 rounded border-slate-300"
                                    checked={editIsActive}
                                    onChange={(event) => setEditIsActive(event.target.checked)}
                                  />
                                  Active
                                </label>
                              </div>

                              {editError ? (
                                <div className="mt-4" role="alert">
                                  <ErrorState message={editError} />
                                </div>
                              ) : null}

                              <div className="mt-4 flex flex-wrap items-center gap-3">
                                <button
                                  type="submit"
                                  disabled={saveEdits.isPending}
                                  className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-60"
                                >
                                  {saveEdits.isPending ? 'Saving…' : 'Save changes'}
                                </button>
                                <button
                                  type="button"
                                  onClick={() => setEditingId(null)}
                                  className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
                                >
                                  Cancel
                                </button>
                              </div>
                            </form>
                          </td>
                        </tr>
                      ) : null}
                    </Fragment>
                  )
                })}
              </tbody>
            </table>
          </div>
          <p className="border-t border-slate-200 px-4 py-3 text-sm text-slate-600">
            {departments.length} department{departments.length === 1 ? '' : 's'} ·{' '}
            {departments.filter((department) => department.isActive).length} active
          </p>
        </div>
      )}
    </div>
  )
}
