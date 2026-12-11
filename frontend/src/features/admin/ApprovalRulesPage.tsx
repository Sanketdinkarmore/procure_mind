import { useMemo, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '../../lib/api'
import { formatMoney, humanize } from '../../lib/format'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { USER_ROLES } from '../../types/users'
import type { ApprovalRule, ApprovalRuleInput } from '../../types/approvalRules'
import { createApprovalRule, listApprovalRules, updateApprovalRule } from './approvalRulesApi'

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 focus:border-sky-500 focus:outline-none focus:ring-2 focus:ring-sky-500/30'

type StepDraft = {
  key: string
  requiredRole: string
  maximumApproverAmount: string
}

function newStep(requiredRole = 'DepartmentManager'): StepDraft {
  return { key: crypto.randomUUID(), requiredRole, maximumApproverAmount: '' }
}

function bandLabel(rule: ApprovalRule) {
  const min = formatMoney(rule.minimumAmount, rule.currencyCode)
  if (rule.maximumAmount === null) return `${min} and above`
  return `${min} – ${formatMoney(rule.maximumAmount, rule.currencyCode)}`
}

/** Bands are inclusive on both ends, so touching bands are not an overlap. */
function findOverlaps(rules: ApprovalRule[]) {
  const active = rules.filter((rule) => rule.isActive)
  const pairs: string[] = []

  for (let i = 0; i < active.length; i += 1) {
    for (let j = i + 1; j < active.length; j += 1) {
      const left = active[i]
      const right = active[j]
      if (left.currencyCode.toUpperCase() !== right.currencyCode.toUpperCase()) continue

      const leftMax = left.maximumAmount ?? Number.POSITIVE_INFINITY
      const rightMax = right.maximumAmount ?? Number.POSITIVE_INFINITY
      if (left.minimumAmount < rightMax && right.minimumAmount < leftMax) {
        pairs.push(`${left.name} overlaps ${right.name}`)
      }
    }
  }

  return pairs
}

/**
 * Reports amount ranges that no active rule covers. A gap below the first band and
 * an open top end are both real, because submission fails when no rule resolves.
 */
function findCoverageGaps(rules: ApprovalRule[]) {
  const active = rules.filter((rule) => rule.isActive)
  const currencies = [...new Set(active.map((rule) => rule.currencyCode.toUpperCase()))]
  const gaps: string[] = []

  currencies.forEach((currency) => {
    const bands = active
      .filter((rule) => rule.currencyCode.toUpperCase() === currency)
      .sort((left, right) => left.minimumAmount - right.minimumAmount)

    let cursor = 0
    let coveredToInfinity = false

    bands.forEach((rule) => {
      if (rule.minimumAmount - cursor > 0.01) {
        gaps.push(
          `${currency}: no rule covers ${formatMoney(cursor, currency)} – ${formatMoney(
            rule.minimumAmount,
            currency,
          )}`,
        )
      }

      if (rule.maximumAmount === null) {
        coveredToInfinity = true
        return
      }

      cursor = Math.max(cursor, rule.maximumAmount)
    })

    if (!coveredToInfinity) {
      gaps.push(
        `${currency}: no rule covers amounts above ${formatMoney(cursor, currency)}`,
      )
    }
  })

  return gaps
}

export function ApprovalRulesPage() {
  const queryClient = useQueryClient()
  const rulesQuery = useQuery({ queryKey: ['approval-rules'], queryFn: listApprovalRules })

  const [editingId, setEditingId] = useState<string | null>(null)
  const [showForm, setShowForm] = useState(false)
  const [name, setName] = useState('')
  const [minimumAmount, setMinimumAmount] = useState('0')
  const [maximumAmount, setMaximumAmount] = useState('')
  const [currencyCode, setCurrencyCode] = useState('INR')
  const [priority, setPriority] = useState('1')
  const [isActive, setIsActive] = useState(true)
  const [steps, setSteps] = useState<StepDraft[]>([newStep()])
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)

  const rules = rulesQuery.data ?? []
  const overlaps = useMemo(() => findOverlaps(rulesQuery.data ?? []), [rulesQuery.data])
  const gaps = useMemo(() => findCoverageGaps(rulesQuery.data ?? []), [rulesQuery.data])

  const save = useMutation({
    mutationFn: (input: ApprovalRuleInput) =>
      editingId ? updateApprovalRule(editingId, input) : createApprovalRule(input),
    onSuccess: (rule) => {
      setNotice(`${editingId ? 'Updated' : 'Created'} approval rule “${rule.name}”.`)
      setActionError(null)
      closeForm()
      void queryClient.invalidateQueries({ queryKey: ['approval-rules'] })
    },
    onError: (error) => {
      setFormError(error instanceof ApiError ? error.message : 'Could not save the rule.')
    },
  })

  function nextPriority() {
    return String(Math.max(0, ...rules.map((rule) => rule.priority)) + 1)
  }

  function closeForm() {
    setEditingId(null)
    setShowForm(false)
    setErrors({})
    setFormError(null)
  }

  function startCreate() {
    setName('')
    setMinimumAmount('0')
    setMaximumAmount('')
    setCurrencyCode('INR')
    setPriority(nextPriority())
    setIsActive(true)
    setSteps([newStep()])
    setEditingId(null)
    setErrors({})
    setFormError(null)
    setNotice(null)
    setShowForm(true)
  }

  function startEdit(rule: ApprovalRule) {
    setName(rule.name)
    setMinimumAmount(String(rule.minimumAmount))
    setMaximumAmount(rule.maximumAmount === null ? '' : String(rule.maximumAmount))
    setCurrencyCode(rule.currencyCode)
    setPriority(String(rule.priority))
    setIsActive(rule.isActive)
    setSteps(
      [...rule.steps]
        .sort((left, right) => left.stepNumber - right.stepNumber)
        .map((step) => ({
          key: step.id,
          requiredRole: step.requiredRole,
          maximumApproverAmount:
            step.maximumApproverAmount === null ? '' : String(step.maximumApproverAmount),
        })),
    )
    setEditingId(rule.id)
    setErrors({})
    setFormError(null)
    setNotice(null)
    setActionError(null)
    setShowForm(true)
  }

  function updateStep(key: string, patch: Partial<StepDraft>) {
    setSteps((current) =>
      current.map((step) => (step.key === key ? { ...step, ...patch } : step)),
    )
  }

  function validate() {
    const next: Record<string, string> = {}
    const minimum = Number(minimumAmount)
    const maximum = maximumAmount.trim() === '' ? null : Number(maximumAmount)

    if (!name.trim()) next.name = 'Give the rule a name.'
    if (minimumAmount.trim() === '' || Number.isNaN(minimum) || minimum < 0)
      next.minimumAmount = 'Enter a minimum of 0 or more.'
    if (maximum !== null && (Number.isNaN(maximum) || maximum < minimum))
      next.maximumAmount = 'The maximum must be at least the minimum.'
    if (!/^[A-Za-z]{3}$/.test(currencyCode.trim()))
      next.currencyCode = 'Use a 3-letter currency code, for example INR.'
    if (!/^\d+$/.test(priority.trim()) || Number(priority) < 1)
      next.priority = 'Priority must be a whole number of 1 or more.'
    if (steps.length === 0) next.steps = 'Add at least one approval step.'

    steps.forEach((step, index) => {
      if (!step.requiredRole) next[`step-${index}-role`] = 'Choose a role.'
      const limit = step.maximumApproverAmount.trim()
      if (limit !== '' && (Number.isNaN(Number(limit)) || Number(limit) < 0))
        next[`step-${index}-limit`] = 'The approver limit must be 0 or more.'
    })

    setErrors(next)
    return Object.keys(next).length === 0
  }

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    setFormError(null)
    if (!validate()) return

    save.mutate({
      name: name.trim(),
      minimumAmount: Number(minimumAmount),
      maximumAmount: maximumAmount.trim() === '' ? null : Number(maximumAmount),
      currencyCode: currencyCode.trim().toUpperCase(),
      isActive,
      priority: Number(priority),
      steps: steps.map((step, index) => ({
        stepNumber: index + 1,
        requiredRole: step.requiredRole,
        maximumApproverAmount:
          step.maximumApproverAmount.trim() === ''
            ? null
            : Number(step.maximumApproverAmount),
      })),
    })
  }

  if (rulesQuery.isPending) {
    return <LoadingBlock label="Loading approval rules…" />
  }

  if (rulesQuery.isError) {
    return (
      <ErrorState
        message={
          rulesQuery.error instanceof ApiError
            ? rulesQuery.error.message
            : 'Could not load approval rules.'
        }
      />
    )
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1 className="text-3xl font-semibold text-slate-900">Approval rules</h1>
          <p className="mt-1 max-w-3xl text-sm text-slate-600">
            These amount bands decide who approves a submitted purchase request. The engine picks
            the active rule with the lowest priority number whose currency matches and whose band
            covers the request total. Steps then run in order.
          </p>
        </div>
        <button
          type="button"
          onClick={() => (showForm && editingId === null ? closeForm() : startCreate())}
          className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 focus:outline-none focus:ring-2 focus:ring-sky-500/40"
        >
          {showForm && editingId === null ? 'Close form' : 'New rule'}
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

      {actionError ? (
        <div role="alert">
          <ErrorState message={actionError} />
        </div>
      ) : null}

      {showForm ? (
        <form onSubmit={onSubmit} className="rounded-2xl border border-slate-200 bg-white/80 p-6">
          <h2 className="text-lg font-medium text-slate-900">
            {editingId ? 'Edit rule' : 'New rule'}
          </h2>

          <div className="mt-4 grid gap-4 md:grid-cols-2">
            <label className="block text-sm font-medium text-slate-700 md:col-span-2">
              Name
              <input
                className={inputClass}
                value={name}
                aria-invalid={Boolean(errors.name)}
                onChange={(event) => {
                  setName(event.target.value)
                  setErrors((current) => ({ ...current, name: '' }))
                }}
                placeholder="Standard — up to 25,000"
              />
              {errors.name ? (
                <span className="mt-1 block text-xs text-rose-600">{errors.name}</span>
              ) : null}
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Minimum amount
              <input placeholder="0.00"
                type="number"
                min="0"
                step="0.01"
                className={inputClass}
                value={minimumAmount}
                aria-invalid={Boolean(errors.minimumAmount)}
                onChange={(event) => {
                  setMinimumAmount(event.target.value)
                  setErrors((current) => ({ ...current, minimumAmount: '' }))
                }}
              />
              {errors.minimumAmount ? (
                <span className="mt-1 block text-xs text-rose-600">{errors.minimumAmount}</span>
              ) : null}
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Maximum amount
              <input
                type="number"
                min="0"
                step="0.01"
                className={inputClass}
                value={maximumAmount}
                aria-invalid={Boolean(errors.maximumAmount)}
                onChange={(event) => {
                  setMaximumAmount(event.target.value)
                  setErrors((current) => ({ ...current, maximumAmount: '' }))
                }}
                placeholder="Leave blank for no upper limit"
              />
              {errors.maximumAmount ? (
                <span className="mt-1 block text-xs text-rose-600">{errors.maximumAmount}</span>
              ) : (
                <span className="mt-1 block text-xs text-slate-500">
                  Both ends are inclusive. Leave blank and this band never ends.
                </span>
              )}
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Currency
              <input placeholder="INR"
                className={inputClass}
                value={currencyCode}
                maxLength={3}
                aria-invalid={Boolean(errors.currencyCode)}
                onChange={(event) => {
                  setCurrencyCode(event.target.value.toUpperCase())
                  setErrors((current) => ({ ...current, currencyCode: '' }))
                }}
              />
              {errors.currencyCode ? (
                <span className="mt-1 block text-xs text-rose-600">{errors.currencyCode}</span>
              ) : null}
            </label>

            <label className="block text-sm font-medium text-slate-700">
              Priority
              <input placeholder="1"
                type="number"
                min="1"
                step="1"
                className={inputClass}
                value={priority}
                aria-invalid={Boolean(errors.priority)}
                onChange={(event) => {
                  setPriority(event.target.value)
                  setErrors((current) => ({ ...current, priority: '' }))
                }}
              />
              {errors.priority ? (
                <span className="mt-1 block text-xs text-rose-600">{errors.priority}</span>
              ) : (
                <span className="mt-1 block text-xs text-slate-500">
                  Lower numbers win when two matching rules overlap.
                </span>
              )}
            </label>

            <label className="flex items-center gap-2 text-sm font-medium text-slate-700 md:col-span-2">
              <input
                type="checkbox"
                className="h-4 w-4 rounded border-slate-300"
                checked={isActive}
                onChange={(event) => setIsActive(event.target.checked)}
              />
              Active — include this rule when matching new submissions
            </label>
          </div>

          <div className="mt-6">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <h3 className="text-sm font-semibold uppercase tracking-wide text-slate-500">
                Approval steps
              </h3>
              <button
                type="button"
                onClick={() => setSteps((current) => [...current, newStep()])}
                className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
              >
                Add step
              </button>
            </div>

            {errors.steps ? (
              <p className="mt-2 text-xs text-rose-600">{errors.steps}</p>
            ) : null}

            <div className="mt-3 space-y-3">
              {steps.map((step, index) => (
                <div
                  key={step.key}
                  className="grid gap-3 rounded-xl border border-slate-200 bg-slate-50/60 p-4 md:grid-cols-12"
                >
                  <p className="text-sm font-medium text-slate-700 md:col-span-2 md:pt-7">
                    Step {index + 1}
                  </p>

                  <label className="block text-sm font-medium text-slate-700 md:col-span-5">
                    Required role
                    <select
                      className={inputClass}
                      value={step.requiredRole}
                      aria-invalid={Boolean(errors[`step-${index}-role`])}
                      onChange={(event) => {
                        updateStep(step.key, { requiredRole: event.target.value })
                        setErrors((current) => ({ ...current, [`step-${index}-role`]: '' }))
                      }}
                    >
                      {USER_ROLES.map((role) => (
                        <option key={role} value={role}>
                          {humanize(role)}
                        </option>
                      ))}
                    </select>
                    {errors[`step-${index}-role`] ? (
                      <span className="mt-1 block text-xs text-rose-600">
                        {errors[`step-${index}-role`]}
                      </span>
                    ) : null}
                  </label>

                  <label className="block text-sm font-medium text-slate-700 md:col-span-3">
                    Approver limit (optional)
                    <input
                      type="number"
                      min="0"
                      step="0.01"
                      className={inputClass}
                      value={step.maximumApproverAmount}
                      aria-invalid={Boolean(errors[`step-${index}-limit`])}
                      onChange={(event) => {
                        updateStep(step.key, { maximumApproverAmount: event.target.value })
                        setErrors((current) => ({ ...current, [`step-${index}-limit`]: '' }))
                      }}
                      placeholder="No limit"
                    />
                    {errors[`step-${index}-limit`] ? (
                      <span className="mt-1 block text-xs text-rose-600">
                        {errors[`step-${index}-limit`]}
                      </span>
                    ) : null}
                  </label>

                  <div className="flex items-end md:col-span-2">
                    <button
                      type="button"
                      disabled={steps.length === 1}
                      onClick={() =>
                        setSteps((current) => current.filter((entry) => entry.key !== step.key))
                      }
                      className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm font-medium text-rose-600 hover:bg-rose-50 disabled:cursor-not-allowed disabled:opacity-40"
                    >
                      Remove
                    </button>
                  </div>
                </div>
              ))}
            </div>
          </div>

          {formError ? (
            <div className="mt-4" role="alert">
              <ErrorState message={formError} />
            </div>
          ) : null}

          <div className="mt-5 flex flex-wrap items-center gap-3">
            <button
              type="submit"
              disabled={save.isPending}
              className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-60"
            >
              {save.isPending ? 'Saving…' : editingId ? 'Save changes' : 'Create rule'}
            </button>
            <button
              type="button"
              onClick={closeForm}
              className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
            >
              Cancel
            </button>
          </div>
        </form>
      ) : null}

      {overlaps.length > 0 ? (
        <div className="rounded-2xl border border-amber-200 bg-amber-50 p-5 text-sm text-amber-900">
          <p className="font-medium">Overlapping bands</p>
          <p className="mt-1 text-amber-800">
            Higher-priority numbers shadow the rest over the shared range. Only one rule can match
            a request, so check this is intended.
          </p>
          <ul className="mt-2 list-disc space-y-1 pl-5">
            {overlaps.map((overlap) => (
              <li key={overlap}>{overlap}</li>
            ))}
          </ul>
        </div>
      ) : null}

      {gaps.length > 0 ? (
        <div className="rounded-2xl border border-amber-200 bg-amber-50 p-5 text-sm text-amber-900">
          <p className="font-medium">Uncovered amounts</p>
          <p className="mt-1 text-amber-800">
            Submission fails when no active rule matches, so a request in one of these ranges
            cannot be approved.
          </p>
          <ul className="mt-2 list-disc space-y-1 pl-5">
            {gaps.map((gap) => (
              <li key={gap}>{gap}</li>
            ))}
          </ul>
        </div>
      ) : null}

      {rules.length === 0 ? (
        <EmptyState
          title="No approval rules yet"
          description="Add a band before anyone submits a purchase request, otherwise submission is rejected."
        />
      ) : (
        <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">Rule</th>
                  <th className="px-4 py-3">Amount band</th>
                  <th className="px-4 py-3">Priority</th>
                  <th className="px-4 py-3">Steps</th>
                  <th className="px-4 py-3">Status</th>
                  <th className="px-4 py-3 text-right">Action</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {rules.map((rule) => (
                  <tr
                    key={rule.id}
                    className={
                      rule.id === editingId
                        ? 'bg-sky-50/70'
                        : rule.isActive
                          ? 'hover:bg-sky-50/60'
                          : 'text-slate-500 hover:bg-slate-50'
                    }
                  >
                    <td className="px-4 py-3">
                      <p className="font-medium text-slate-900">{rule.name}</p>
                      <p className="text-xs text-slate-500">{rule.currencyCode}</p>
                    </td>
                    <td className="px-4 py-3">{bandLabel(rule)}</td>
                    <td className="px-4 py-3">{rule.priority}</td>
                    <td className="px-4 py-3">
                      <ol className="space-y-1">
                        {[...rule.steps]
                          .sort((left, right) => left.stepNumber - right.stepNumber)
                          .map((step) => (
                            <li key={step.id}>
                              <span className="font-medium text-slate-700">
                                {step.stepNumber}. {humanize(step.requiredRole)}
                              </span>
                              {step.maximumApproverAmount !== null ? (
                                <span className="text-xs text-slate-500">
                                  {' '}
                                  (up to{' '}
                                  {formatMoney(step.maximumApproverAmount, rule.currencyCode)})
                                </span>
                              ) : null}
                            </li>
                          ))}
                      </ol>
                    </td>
                    <td className="px-4 py-3">
                      <span
                        className={
                          rule.isActive
                            ? 'rounded-full bg-emerald-100 px-2 py-0.5 text-xs font-medium text-emerald-800'
                            : 'rounded-full bg-slate-200 px-2 py-0.5 text-xs font-medium text-slate-700'
                        }
                      >
                        {rule.isActive ? 'Active' : 'Inactive'}
                      </span>
                    </td>
                    <td className="px-4 py-3 text-right">
                      <button
                        type="button"
                        onClick={() => startEdit(rule)}
                        className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
                      >
                        Edit
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="border-t border-slate-200 px-4 py-3 text-sm text-slate-600">
            {rules.length} rule{rules.length === 1 ? '' : 's'} · changes apply to new submissions
            only. Approvals already in progress keep the steps they were created with.
          </p>
        </div>
      )}
    </div>
  )
}
