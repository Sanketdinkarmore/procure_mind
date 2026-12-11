import { Fragment, useMemo, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '../../lib/api'
import { formatDate, humanize } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { Pagination } from '../../components/Pagination'
import { PasswordInput } from '../../components/PasswordInput'
import { useAuth } from '../auth/AuthContext'
import {
  createUser,
  listDepartments,
  listUsers,
  setUserActive,
  setUserRoles,
  updateUser,
} from './usersApi'
import { USER_ROLES, type CreateUserInput, type User } from '../../types/users'

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 focus:border-sky-500 focus:outline-none focus:ring-2 focus:ring-sky-500/30'

type StatusFilter = 'all' | 'active' | 'inactive'

function passwordIssues(value: string) {
  const issues: string[] = []
  if (value.length < 8) issues.push('at least 8 characters')
  if (!/[a-z]/.test(value)) issues.push('a lowercase letter')
  if (!/[A-Z]/.test(value)) issues.push('an uppercase letter')
  if (!/\d/.test(value)) issues.push('a digit')
  if (!/[^A-Za-z0-9]/.test(value)) issues.push('a symbol')
  return issues
}

function sameRoles(left: string[], right: string[]) {
  return [...left].sort().join('|') === [...right].sort().join('|')
}

export function UsersPage() {
  const { user: currentUser } = useAuth()
  const queryClient = useQueryClient()

  const usersQuery = useQuery({ queryKey: ['users'], queryFn: listUsers })
  const departmentsQuery = useQuery({
    queryKey: ['departments'],
    queryFn: listDepartments,
    staleTime: 60_000,
  })

  const departments = useMemo(
    () => (departmentsQuery.data ?? []).filter((department) => department.isActive),
    [departmentsQuery.data],
  )
  const departmentNames = useMemo(
    () =>
      new Map(
        (departmentsQuery.data ?? []).map((department) => [department.id, department.name]),
      ),
    [departmentsQuery.data],
  )

  const [showForm, setShowForm] = useState(false)
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [firstName, setFirstName] = useState('')
  const [lastName, setLastName] = useState('')
  const [departmentId, setDepartmentId] = useState('')
  const [roles, setRoles] = useState<string[]>(['Requester'])
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)

  const [search, setSearch] = useState('')
  const [statusFilter, setStatusFilter] = useState<StatusFilter>('all')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(10)

  const [editingId, setEditingId] = useState<string | null>(null)
  const [editFirstName, setEditFirstName] = useState('')
  const [editLastName, setEditLastName] = useState('')
  const [editDepartmentId, setEditDepartmentId] = useState('')
  const [editRoles, setEditRoles] = useState<string[]>([])
  const [editErrors, setEditErrors] = useState<Record<string, string>>({})
  const [editFormError, setEditFormError] = useState<string | null>(null)

  const create = useMutation({
    mutationFn: (input: CreateUserInput) => createUser(input),
    onSuccess: (created) => {
      setNotice(`Created ${created.email}. They can sign in with the password you set.`)
      setActionError(null)
      setEmail('')
      setPassword('')
      setFirstName('')
      setLastName('')
      setDepartmentId('')
      setRoles(['Requester'])
      setErrors({})
      setFormError(null)
      setShowForm(false)
      void queryClient.invalidateQueries({ queryKey: ['users'] })
    },
    onError: (error) => {
      setFormError(error instanceof ApiError ? error.message : 'Could not create the user.')
    },
  })

  const saveEdits = useMutation({
    mutationFn: async (input: {
      user: User
      firstName: string
      lastName: string
      departmentId: string | null
      roles: string[]
    }) => {
      const updated = await updateUser(input.user.id, {
        firstName: input.firstName,
        lastName: input.lastName,
        departmentId: input.departmentId,
      })

      if (sameRoles(input.user.roles, input.roles)) {
        return updated
      }

      return setUserRoles(input.user.id, input.roles)
    },
    onSuccess: (updated) => {
      setNotice(`Saved changes to ${updated.email}.`)
      setActionError(null)
      setEditingId(null)
      setEditErrors({})
      setEditFormError(null)
      void queryClient.invalidateQueries({ queryKey: ['users'] })
    },
    onError: (error) => {
      setEditFormError(error instanceof ApiError ? error.message : 'Could not save the user.')
    },
  })

  const toggleStatus = useMutation({
    mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) =>
      setUserActive(id, isActive),
    onSuccess: (updated) => {
      setActionError(null)
      setNotice(`${updated.email} is now ${updated.isActive ? 'active' : 'deactivated'}.`)
      if (editingId === updated.id) setEditingId(null)
      void queryClient.invalidateQueries({ queryKey: ['users'] })
    },
    onError: (error) => {
      setActionError(
        error instanceof ApiError ? error.message : 'Could not update the account status.',
      )
    },
  })

  const users = usersQuery.data ?? []
  const activeCount = users.filter((user) => user.isActive).length

  const filteredUsers = useMemo(() => {
    const needle = search.trim().toLowerCase()
    const all = usersQuery.data ?? []

    return all.filter((user) => {
      if (statusFilter === 'active' && !user.isActive) return false
      if (statusFilter === 'inactive' && user.isActive) return false
      if (!needle) return true

      const department = user.departmentId ? departmentNames.get(user.departmentId) ?? '' : ''
      return [user.firstName, user.lastName, user.email, department].some((value) =>
        value.toLowerCase().includes(needle),
      )
    })
  }, [usersQuery.data, search, statusFilter, departmentNames])

  const totalPages = Math.max(1, Math.ceil(filteredUsers.length / pageSize))
  const currentPage = Math.min(page, totalPages)
  const visibleUsers = filteredUsers.slice(
    (currentPage - 1) * pageSize,
    currentPage * pageSize,
  )

  function toggleRole(role: string) {
    setRoles((current) =>
      current.includes(role) ? current.filter((value) => value !== role) : [...current, role],
    )
    setErrors((current) => ({ ...current, roles: '' }))
  }

  function validate() {
    const next: Record<string, string> = {}
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim())) next.email = 'Enter a valid email address.'
    if (!firstName.trim()) next.firstName = 'First name is required.'
    if (!lastName.trim()) next.lastName = 'Last name is required.'
    if (roles.length === 0) next.roles = 'Pick at least one role.'
    const issues = passwordIssues(password)
    if (issues.length > 0) next.password = `Password needs ${issues.join(', ')}.`
    setErrors(next)
    return Object.keys(next).length === 0
  }

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    setFormError(null)
    if (!validate()) return

    create.mutate({
      email: email.trim().toLowerCase(),
      password,
      firstName: firstName.trim(),
      lastName: lastName.trim(),
      departmentId: departmentId || null,
      roles,
    })
  }

  function startEditing(user: User) {
    setEditingId(user.id)
    setEditFirstName(user.firstName)
    setEditLastName(user.lastName)
    setEditDepartmentId(user.departmentId ?? '')
    setEditRoles(user.roles)
    setEditErrors({})
    setEditFormError(null)
    setActionError(null)
  }

  function toggleEditRole(role: string) {
    setEditRoles((current) =>
      current.includes(role) ? current.filter((value) => value !== role) : [...current, role],
    )
    setEditErrors((current) => ({ ...current, roles: '' }))
  }

  function onSaveEdits(event: FormEvent, user: User) {
    event.preventDefault()
    setEditFormError(null)

    const next: Record<string, string> = {}
    if (!editFirstName.trim()) next.firstName = 'First name is required.'
    if (!editLastName.trim()) next.lastName = 'Last name is required.'
    if (editRoles.length === 0) next.roles = 'Pick at least one role.'
    setEditErrors(next)
    if (Object.keys(next).length > 0) return

    saveEdits.mutate({
      user,
      firstName: editFirstName.trim(),
      lastName: editLastName.trim(),
      departmentId: editDepartmentId || null,
      roles: editRoles,
    })
  }

  if (usersQuery.isPending) {
    return <LoadingBlock label="Loading users…" />
  }

  if (usersQuery.isError) {
    return (
      <ErrorState
        message={
          usersQuery.error instanceof ApiError
            ? usersQuery.error.message
            : 'Could not load users.'
        }
      />
    )
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1 className="text-3xl font-semibold text-slate-900">Users</h1>
          <p className="mt-1 text-sm text-slate-600">
            Create accounts, assign a department and roles, and switch access on or off. Accounts
            are created here — there is no self-service sign-up.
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
          {showForm ? 'Close form' : 'New user'}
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
        <form onSubmit={onSubmit} className="rounded-2xl border border-slate-200 bg-white/80 p-6">
          <h2 className="text-lg font-medium text-slate-900">New user</h2>

          <div className="mt-4 grid gap-4 md:grid-cols-2">
            <label className="block text-sm font-medium text-slate-700">
              Email
              <input
                type="email"
                className={inputClass}
                value={email}
                aria-invalid={Boolean(errors.email)}
                onChange={(event) => {
                  setEmail(event.target.value)
                  setErrors((current) => ({ ...current, email: '' }))
                }}
                placeholder="new.person@procuremind.local"
              />
              {errors.email ? (
                <span className="mt-1 block text-xs text-rose-600">{errors.email}</span>
              ) : null}
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Temporary password
              <PasswordInput
                className={inputClass}
                value={password}
                aria-invalid={Boolean(errors.password)}
                onChange={(event) => {
                  setPassword(event.target.value)
                  setErrors((current) => ({ ...current, password: '' }))
                }}
                autoComplete="new-password"
              />
              {errors.password ? (
                <span className="mt-1 block text-xs text-rose-600">{errors.password}</span>
              ) : (
                <span className="mt-1 block text-xs text-slate-500">
                  At least 8 characters with upper and lower case, a digit and a symbol.
                </span>
              )}
            </label>

            <label className="block text-sm font-medium text-slate-700">
              First name
              <input placeholder="Dana"
                className={inputClass}
                value={firstName}
                aria-invalid={Boolean(errors.firstName)}
                onChange={(event) => {
                  setFirstName(event.target.value)
                  setErrors((current) => ({ ...current, firstName: '' }))
                }}
              />
              {errors.firstName ? (
                <span className="mt-1 block text-xs text-rose-600">{errors.firstName}</span>
              ) : null}
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Last name
              <input placeholder="Reed"
                className={inputClass}
                value={lastName}
                aria-invalid={Boolean(errors.lastName)}
                onChange={(event) => {
                  setLastName(event.target.value)
                  setErrors((current) => ({ ...current, lastName: '' }))
                }}
              />
              {errors.lastName ? (
                <span className="mt-1 block text-xs text-rose-600">{errors.lastName}</span>
              ) : null}
            </label>

            <label className="block text-sm font-medium text-slate-700 md:col-span-2">
              Department
              <select
                className={inputClass}
                value={departmentId}
                onChange={(event) => setDepartmentId(event.target.value)}
              >
                <option value="">No department (organisation-wide)</option>
                {departments.map((department) => (
                  <option key={department.id} value={department.id}>
                    {department.name}
                  </option>
                ))}
              </select>
              <span className="mt-1 block text-xs text-slate-500">
                Requesters can only raise requests for their own department.
              </span>
            </label>

            <fieldset className="md:col-span-2">
              <legend className="text-sm font-medium text-slate-700">Roles</legend>
              <div className="mt-2 flex flex-wrap gap-4">
                {USER_ROLES.map((role) => (
                  <label key={role} className="flex items-center gap-2 text-sm text-slate-700">
                    <input
                      type="checkbox"
                      className="h-4 w-4 rounded border-slate-300"
                      checked={roles.includes(role)}
                      onChange={() => toggleRole(role)}
                    />
                    {humanize(role)}
                  </label>
                ))}
              </div>
              {errors.roles ? (
                <span className="mt-1 block text-xs text-rose-600">{errors.roles}</span>
              ) : null}
            </fieldset>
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
              className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 focus:outline-none focus:ring-2 focus:ring-sky-500/40 disabled:opacity-60"
            >
              {create.isPending ? 'Creating…' : 'Create user'}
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

      {users.length === 0 ? (
        <EmptyState
          title="No users yet"
          description="Create the first account to let someone sign in."
        />
      ) : (
        <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
          <div className="flex flex-wrap items-end justify-between gap-3 border-b border-slate-200 p-4">
            <label className="block text-sm font-medium text-slate-700">
              Search
              <input
                className={`${inputClass} md:w-80`}
                value={search}
                onChange={(event) => {
                  setSearch(event.target.value)
                  setPage(1)
                }}
                placeholder="Name, email or department"
              />
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Status
              <select
                className={inputClass}
                value={statusFilter}
                onChange={(event) => {
                  setStatusFilter(event.target.value as StatusFilter)
                  setPage(1)
                }}
              >
                <option value="all">All accounts</option>
                <option value="active">Active only</option>
                <option value="inactive">Deactivated only</option>
              </select>
            </label>
          </div>

          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">User</th>
                  <th className="px-4 py-3">Department</th>
                  <th className="px-4 py-3">Roles</th>
                  <th className="px-4 py-3">Status</th>
                  <th className="px-4 py-3">Created</th>
                  <th className="px-4 py-3 text-right">Access</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {visibleUsers.map((user) => {
                  const isSelf = currentUser?.id === user.id
                  const pending = toggleStatus.isPending && toggleStatus.variables?.id === user.id
                  const isEditing = editingId === user.id

                  return (
                    <Fragment key={user.id}>
                      <tr className={isEditing ? 'bg-sky-50/70' : 'hover:bg-sky-50/60'}>
                        <td className="px-4 py-3">
                          <p className="font-medium text-slate-900">
                            {user.firstName} {user.lastName}
                            {isSelf ? (
                              <span className="ml-2 rounded-full bg-slate-100 px-2 py-0.5 text-xs font-medium text-slate-600">
                                You
                              </span>
                            ) : null}
                          </p>
                          <p className="text-xs text-slate-500">{user.email}</p>
                        </td>
                        <td className="px-4 py-3 text-slate-700">
                          {user.departmentId
                            ? departmentNames.get(user.departmentId) ?? 'Unknown department'
                            : '—'}
                        </td>
                        <td className="px-4 py-3">
                          <div className="flex flex-wrap gap-1">
                            {user.roles.map((role) => (
                              <span
                                key={role}
                                className="rounded-full bg-sky-100 px-2 py-0.5 text-xs font-medium text-sky-900"
                              >
                                {humanize(role)}
                              </span>
                            ))}
                          </div>
                        </td>
                        <td className="px-4 py-3">
                          <span
                            className={
                              user.isActive
                                ? 'rounded-full bg-emerald-100 px-2 py-0.5 text-xs font-medium text-emerald-800'
                                : 'rounded-full bg-slate-200 px-2 py-0.5 text-xs font-medium text-slate-700'
                            }
                          >
                            {user.isActive ? 'Active' : 'Deactivated'}
                          </span>
                        </td>
                        <td className="px-4 py-3 text-slate-700">
                          {formatDate(user.createdAtUtc)}
                        </td>
                        <td className="px-4 py-3 text-right">
                          <div className="flex flex-wrap justify-end gap-2">
                            <button
                              type="button"
                              onClick={() => (isEditing ? setEditingId(null) : startEditing(user))}
                              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
                            >
                              {isEditing ? 'Close' : 'Edit'}
                            </button>
                            <button
                              type="button"
                              disabled={pending || isSelf}
                              title={isSelf ? 'You cannot change your own access.' : undefined}
                              onClick={() =>
                                toggleStatus.mutate({ id: user.id, isActive: !user.isActive })
                              }
                              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50 disabled:cursor-not-allowed disabled:opacity-40"
                            >
                              {pending ? 'Saving…' : user.isActive ? 'Deactivate' : 'Activate'}
                            </button>
                          </div>
                        </td>
                      </tr>

                      {isEditing ? (
                        <tr>
                          <td colSpan={6} className="bg-sky-50/40 px-4 py-5">
                            <form onSubmit={(event) => onSaveEdits(event, user)}>
                              <div className="flex flex-wrap items-baseline justify-between gap-2">
                                <h2 className="text-base font-medium text-slate-900">
                                  Edit {user.email}
                                </h2>
                                <p className="text-xs text-slate-500">
                                  The email address is the sign-in name and cannot be changed here.
                                </p>
                              </div>

                              <div className="mt-4 grid gap-4 md:grid-cols-2">
                                <label className="block text-sm font-medium text-slate-700">
                                  First name
                                  <input placeholder="Dana"
                                    className={inputClass}
                                    value={editFirstName}
                                    aria-invalid={Boolean(editErrors.firstName)}
                                    onChange={(event) => {
                                      setEditFirstName(event.target.value)
                                      setEditErrors((current) => ({ ...current, firstName: '' }))
                                    }}
                                  />
                                  {editErrors.firstName ? (
                                    <span className="mt-1 block text-xs text-rose-600">
                                      {editErrors.firstName}
                                    </span>
                                  ) : null}
                                </label>

                                <label className="block text-sm font-medium text-slate-700">
                                  Last name
                                  <input placeholder="Reed"
                                    className={inputClass}
                                    value={editLastName}
                                    aria-invalid={Boolean(editErrors.lastName)}
                                    onChange={(event) => {
                                      setEditLastName(event.target.value)
                                      setEditErrors((current) => ({ ...current, lastName: '' }))
                                    }}
                                  />
                                  {editErrors.lastName ? (
                                    <span className="mt-1 block text-xs text-rose-600">
                                      {editErrors.lastName}
                                    </span>
                                  ) : null}
                                </label>

                                <label className="block text-sm font-medium text-slate-700 md:col-span-2">
                                  Department
                                  <select
                                    className={inputClass}
                                    value={editDepartmentId}
                                    onChange={(event) => setEditDepartmentId(event.target.value)}
                                  >
                                    <option value="">No department (organisation-wide)</option>
                                    {departments.map((department) => (
                                      <option key={department.id} value={department.id}>
                                        {department.name}
                                      </option>
                                    ))}
                                  </select>
                                </label>

                                <fieldset className="md:col-span-2">
                                  <legend className="text-sm font-medium text-slate-700">Roles</legend>
                                  <div className="mt-2 flex flex-wrap gap-4">
                                    {USER_ROLES.map((role) => (
                                      <label
                                        key={role}
                                        className={`flex items-center gap-2 text-sm ${
                                          isSelf ? 'text-slate-400' : 'text-slate-700'
                                        }`}
                                      >
                                        <input
                                          type="checkbox"
                                          className="h-4 w-4 rounded border-slate-300"
                                          checked={editRoles.includes(role)}
                                          disabled={isSelf}
                                          onChange={() => toggleEditRole(role)}
                                        />
                                        {humanize(role)}
                                      </label>
                                    ))}
                                  </div>
                                  {isSelf ? (
                                    <span className="mt-1 block text-xs text-slate-500">
                                      You cannot change your own roles — another administrator has
                                      to do it.
                                    </span>
                                  ) : null}
                                  {editErrors.roles ? (
                                    <span className="mt-1 block text-xs text-rose-600">
                                      {editErrors.roles}
                                    </span>
                                  ) : null}
                                </fieldset>
                              </div>

                              {editFormError ? (
                                <div className="mt-4" role="alert">
                                  <ErrorState message={editFormError} />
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

          <div className="space-y-2 border-t border-slate-200 px-4 py-3">
            <Pagination
              page={currentPage}
              pageSize={pageSize}
              total={filteredUsers.length}
              itemLabel={`account${filteredUsers.length === 1 ? '' : 's'}`}
              onPageChange={setPage}
              onPageSizeChange={(size) => {
                setPageSize(size)
                setPage(1)
              }}
            />
            <p className="text-sm text-slate-600">
              {filteredUsers.length !== users.length
                ? `Filtered from ${users.length} accounts. `
                : ''}
              {activeCount} active · deactivated users keep their history but cannot sign in.
            </p>
          </div>
        </div>
      )}
    </div>
  )
}
