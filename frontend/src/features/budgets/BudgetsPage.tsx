import { useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '../../lib/api'
import { formatMoney } from '../../lib/format'
import { useAuth } from '../auth/AuthContext'
import { ROLE } from '../../lib/roles'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { listDepartments } from '../admin/departmentsApi'
import { createBudget, deleteBudget, listBudgets, listBudgetPositions, updateBudget } from './budgetsApi'
import type { BudgetPosition } from '../../types/budgets'

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 focus:border-sky-500 focus:outline-none focus:ring-2 focus:ring-sky-500/30'

export function BudgetsPage() {
  const { user } = useAuth()
  const queryClient = useQueryClient()
  const isAdmin = user?.roles.includes(ROLE.admin) ?? false

  const [year, setYear] = useState(new Date().getFullYear())
  const [showForm, setShowForm] = useState(false)
  const [departmentId, setDepartmentId] = useState('')
  const [currencyCode, setCurrencyCode] = useState('INR')
  const [amount, setAmount] = useState('')
  const [notes, setNotes] = useState('')
  const [formError, setFormError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [editingId, setEditingId] = useState<string | null>(null)
  const [editAmount, setEditAmount] = useState('')
  const [editNotes, setEditNotes] = useState('')

  const positionsQuery = useQuery({
    queryKey: ['budget-positions', year],
    queryFn: () => listBudgetPositions(year),
  })

  const budgetsQuery = useQuery({
    queryKey: ['budgets', year],
    queryFn: () => listBudgets(year),
  })

  const departmentsQuery = useQuery({
    queryKey: ['departments'],
    queryFn: listDepartments,
    enabled: isAdmin,
  })

  const create = useMutation({
    mutationFn: createBudget,
    onSuccess: (created) => {
      setNotice(`Budget set for ${created.departmentName} (${created.fiscalYear}).`)
      setFormError(null)
      setShowForm(false)
      setAmount('')
      setNotes('')
      setDepartmentId('')
      void queryClient.invalidateQueries({ queryKey: ['budget-positions'] })
      void queryClient.invalidateQueries({ queryKey: ['budgets'] })
    },
    onError: (error) =>
      setFormError(error instanceof ApiError ? error.message : 'Could not save the budget.'),
  })

  const save = useMutation({
    mutationFn: (budgetId: string) =>
      updateBudget(budgetId, Number(editAmount), editNotes.trim() || null),
    onSuccess: () => {
      setNotice('Budget updated.')
      setEditingId(null)
      void queryClient.invalidateQueries({ queryKey: ['budget-positions'] })
      void queryClient.invalidateQueries({ queryKey: ['budgets'] })
    },
    onError: (error) =>
      setNotice(error instanceof ApiError ? error.message : 'Could not update the budget.'),
  })

  const remove = useMutation({
    mutationFn: deleteBudget,
    onSuccess: () => {
      setNotice('Budget removed; spend in that department is no longer capped.')
      void queryClient.invalidateQueries({ queryKey: ['budget-positions'] })
      void queryClient.invalidateQueries({ queryKey: ['budgets'] })
    },
    onError: (error) =>
      setNotice(error instanceof ApiError ? error.message : 'Could not remove the budget.'),
  })

  function onCreate(event: FormEvent) {
    event.preventDefault()
    setFormError(null)

    if (!departmentId) {
      setFormError('Choose a department.')
      return
    }

    const parsed = Number(amount)
    if (!Number.isFinite(parsed) || parsed < 0) {
      setFormError('Enter a budget amount of zero or more.')
      return
    }

    create.mutate({
      departmentId,
      fiscalYear: year,
      currencyCode: currencyCode.trim().toUpperCase() || 'INR',
      amount: parsed,
      notes: notes.trim() || null,
    })
  }

  if (positionsQuery.isPending) {
    return <LoadingBlock label="Loading budgets…" />
  }

  if (positionsQuery.isError) {
    return (
      <ErrorState
        message={
          positionsQuery.error instanceof ApiError
            ? positionsQuery.error.message
            : 'Could not load department budgets.'
        }
      />
    )
  }

  const positions = positionsQuery.data ?? []
  const budgets = budgetsQuery.data ?? []
  const budgetByDepartment = new Map(budgets.map((budget) => [budget.id, budget]))

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1 className="text-3xl font-semibold text-slate-900">Department budgets</h1>
          <p className="mt-1 max-w-3xl text-sm text-slate-600">
            Each department's limit for the year. Committed spend comes from approved and issued
            purchase orders, actual spend from recorded invoice payments. A request is blocked at
            submission, and a purchase order again before it is issued, when the spend would exceed
            what is left.
          </p>
        </div>

        <div className="flex items-end gap-3">
          <label className="block text-sm font-medium text-slate-700">
            Fiscal year
            <input
              type="number"
              className={inputClass}
              value={year}
              onChange={(event) => setYear(Number(event.target.value) || new Date().getFullYear())}
              placeholder="2026"
            />
          </label>
          {isAdmin ? (
            <button
              type="button"
              onClick={() => {
                setShowForm((open) => !open)
                setFormError(null)
                setNotice(null)
              }}
              className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800"
            >
              {showForm ? 'Close form' : 'Set budget'}
            </button>
          ) : null}
        </div>
      </div>

      {notice ? (
        <div role="status" className="rounded-2xl border border-emerald-200 bg-emerald-50 p-4 text-sm text-emerald-800">
          {notice}
        </div>
      ) : null}

      {showForm && isAdmin ? (
        <form onSubmit={onCreate} className="rounded-2xl border border-slate-200 bg-white/80 p-6">
          <h2 className="text-lg font-medium text-slate-900">Set a department budget</h2>
          <div className="mt-4 grid gap-4 md:grid-cols-4">
            <label className="block text-sm font-medium text-slate-700">
              Department
              <select
                className={inputClass}
                value={departmentId}
                onChange={(event) => setDepartmentId(event.target.value)}
              >
                <option value="">Choose a department</option>
                {(departmentsQuery.data ?? [])
                  .filter((department) => department.isActive)
                  .map((department) => (
                    <option key={department.id} value={department.id}>
                      {department.name}
                    </option>
                  ))}
              </select>
            </label>
            <label className="block text-sm font-medium text-slate-700">
              Currency
              <input
                className={inputClass}
                value={currencyCode}
                maxLength={3}
                onChange={(event) => setCurrencyCode(event.target.value.toUpperCase())}
                placeholder="INR"
              />
            </label>
            <label className="block text-sm font-medium text-slate-700">
              Amount
              <input
                type="number"
                min="0"
                step="0.01"
                className={inputClass}
                value={amount}
                onChange={(event) => setAmount(event.target.value)}
                placeholder="500000"
              />
            </label>
            <label className="block text-sm font-medium text-slate-700">
              Notes
              <input
                className={inputClass}
                value={notes}
                onChange={(event) => setNotes(event.target.value)}
                placeholder="Annual operating budget approved by board"
              />
            </label>
          </div>

          {formError ? (
            <div className="mt-4" role="alert">
              <ErrorState message={formError} />
            </div>
          ) : null}

          <div className="mt-5 flex gap-3">
            <button
              type="submit"
              disabled={create.isPending}
              className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-60"
            >
              {create.isPending ? 'Saving…' : 'Save budget'}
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

      {positions.length === 0 ? (
        <EmptyState
          title="No departments to budget yet"
          description="Create a department first, then give it an annual spending limit."
        />
      ) : (
        <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">Department</th>
                  <th className="px-4 py-3 text-right">Budget</th>
                  <th className="px-4 py-3 text-right">Committed</th>
                  <th className="px-4 py-3 text-right">Paid</th>
                  <th className="px-4 py-3 text-right">Pending requests</th>
                  <th className="px-4 py-3 text-right">Available</th>
                  <th className="px-4 py-3">Used</th>
                  {isAdmin ? <th className="px-4 py-3 text-right">Actions</th> : null}
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {positions.map((position) => (
                  <BudgetRow
                    key={`${position.departmentId}-${position.currencyCode}`}
                    position={position}
                    isAdmin={isAdmin}
                    editingId={editingId}
                    editAmount={editAmount}
                    editNotes={editNotes}
                    onEditAmount={setEditAmount}
                    onEditNotes={setEditNotes}
                    onStartEditing={() => {
                      const budget = position.budgetId
                        ? budgetByDepartment.get(position.budgetId)
                        : undefined
                      setEditingId(position.budgetId)
                      setEditAmount(String(budget?.amount ?? position.budgetAmount))
                      setEditNotes(budget?.notes ?? '')
                    }}
                    onCancel={() => setEditingId(null)}
                    onSave={() => position.budgetId && save.mutate(position.budgetId)}
                    onDelete={() => position.budgetId && remove.mutate(position.budgetId)}
                    saving={save.isPending}
                  />
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  )
}

type BudgetRowProps = {
  position: BudgetPosition
  isAdmin: boolean
  editingId: string | null
  editAmount: string
  editNotes: string
  onEditAmount: (value: string) => void
  onEditNotes: (value: string) => void
  onStartEditing: () => void
  onCancel: () => void
  onSave: () => void
  onDelete: () => void
  saving: boolean
}

function BudgetRow({
  position,
  isAdmin,
  editingId,
  editAmount,
  editNotes,
  onEditAmount,
  onEditNotes,
  onStartEditing,
  onCancel,
  onSave,
  onDelete,
  saving,
}: BudgetRowProps) {
  const isEditing = editingId === position.budgetId && position.budgetId !== null
  const used = Math.min(position.utilisationPercent, 100)

  return (
    <>
      <tr className="hover:bg-sky-50/60">
        <td className="px-4 py-3 font-medium text-slate-900">
          {position.departmentName}
          <span className="ml-2 text-xs font-normal text-slate-500">{position.currencyCode}</span>
        </td>
        <td className="px-4 py-3 text-right">
          {position.budgetId ? formatMoney(position.budgetAmount, position.currencyCode) : 'Not set'}
        </td>
        <td className="px-4 py-3 text-right">{formatMoney(position.committedAmount, position.currencyCode)}</td>
        <td className="px-4 py-3 text-right">{formatMoney(position.paidAmount, position.currencyCode)}</td>
        <td className="px-4 py-3 text-right text-slate-500">
          {formatMoney(position.pendingRequestAmount, position.currencyCode)}
        </td>
        <td
          className={`px-4 py-3 text-right font-medium ${
            position.availableAmount < 0 ? 'text-rose-700' : 'text-emerald-700'
          }`}
        >
          {formatMoney(position.availableAmount, position.currencyCode)}
        </td>
        <td className="px-4 py-3">
          <div className="flex items-center gap-2">
            <div className="h-2 w-24 overflow-hidden rounded-full bg-slate-200">
              <div
                className={`h-2 rounded-full ${
                  position.utilisationPercent > 100
                    ? 'bg-rose-600'
                    : position.utilisationPercent > 80
                      ? 'bg-amber-500'
                      : 'bg-emerald-500'
                }`}
                style={{ width: `${used}%` }}
              />
            </div>
            <span className="text-xs text-slate-600">{position.utilisationPercent.toFixed(1)}%</span>
          </div>
        </td>
        {isAdmin ? (
          <td className="px-4 py-3 text-right">
            <div className="flex justify-end gap-2">
              {position.budgetId ? (
                <>
                  <button
                    type="button"
                    onClick={isEditing ? onCancel : onStartEditing}
                    className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 hover:bg-slate-50"
                  >
                    {isEditing ? 'Close' : 'Edit'}
                  </button>
                  <button
                    type="button"
                    onClick={onDelete}
                    className="rounded-lg border border-rose-200 bg-white px-3 py-1.5 text-xs font-medium text-rose-700 hover:bg-rose-50"
                  >
                    Remove
                  </button>
                </>
              ) : (
                <span className="text-xs text-slate-500">No limit</span>
              )}
            </div>
          </td>
        ) : null}
      </tr>

      {isEditing ? (
        <tr>
          <td colSpan={isAdmin ? 8 : 7} className="bg-sky-50/40 px-4 py-4">
            <div className="flex flex-wrap items-end gap-3">
              <label className="block text-sm font-medium text-slate-700">
                Amount
                <input
                  type="number"
                  min="0"
                  step="0.01"
                  className={inputClass}
                  value={editAmount}
                  onChange={(event) => onEditAmount(event.target.value)}
                  placeholder="750000"
                />
              </label>
              <label className="block flex-1 text-sm font-medium text-slate-700">
                Notes
                <input
                  className={inputClass}
                  value={editNotes}
                  onChange={(event) => onEditNotes(event.target.value)}
                  placeholder="Why this limit was set"
                />
              </label>
              <button
                type="button"
                onClick={onSave}
                disabled={saving}
                className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-60"
              >
                {saving ? 'Saving…' : 'Save changes'}
              </button>
            </div>
          </td>
        </tr>
      ) : null}
    </>
  )
}
