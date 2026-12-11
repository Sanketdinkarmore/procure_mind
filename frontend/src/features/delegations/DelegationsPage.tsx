import { useMemo, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '../../lib/api'
import { formatDate } from '../../lib/format'
import { useAuth } from '../auth/AuthContext'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import {
  createDelegation,
  deleteDelegation,
  listCandidates,
  listMyDelegations,
  updateDelegation,
} from './delegationsApi'

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 focus:border-sky-500 focus:outline-none focus:ring-2 focus:ring-sky-500/30'

function today() {
  return new Date().toISOString().slice(0, 10)
}

function inDays(days: number) {
  const date = new Date()
  date.setDate(date.getDate() + days)
  return date.toISOString().slice(0, 10)
}

export function DelegationsPage() {
  const { user } = useAuth()
  const queryClient = useQueryClient()

  const [delegateUserId, setDelegateUserId] = useState('')
  const [role, setRole] = useState('')
  const [startsOn, setStartsOn] = useState(today())
  const [endsOn, setEndsOn] = useState(inDays(7))
  const [reason, setReason] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)

  const candidatesQuery = useQuery({ queryKey: ['delegation-candidates'], queryFn: listCandidates })
  const mineQuery = useQuery({ queryKey: ['delegations'], queryFn: listMyDelegations })

  const selected = useMemo(
    () => (candidatesQuery.data ?? []).find((candidate) => candidate.id === delegateUserId),
    [candidatesQuery.data, delegateUserId],
  )

  const create = useMutation({
    mutationFn: createDelegation,
    onSuccess: (created) => {
      setNotice(`Approvals delegated to ${created.delegateName} until ${formatDate(created.endsOn)}.`)
      setError(null)
      setDelegateUserId('')
      setRole('')
      setReason('')
      void queryClient.invalidateQueries({ queryKey: ['delegations'] })
    },
    onError: (err) =>
      setError(err instanceof ApiError ? err.message : 'Could not create the delegation.'),
  })

  const toggle = useMutation({
    mutationFn: (input: { id: string; isActive: boolean; startsOn: string; endsOn: string; reason: string | null }) =>
      updateDelegation(input.id, {
        startsOn: input.startsOn,
        endsOn: input.endsOn,
        isActive: input.isActive,
        reason: input.reason,
      }),
    onSuccess: () => {
      setNotice('Delegation updated.')
      void queryClient.invalidateQueries({ queryKey: ['delegations'] })
    },
    onError: (err) =>
      setError(err instanceof ApiError ? err.message : 'Could not update the delegation.'),
  })

  const remove = useMutation({
    mutationFn: deleteDelegation,
    onSuccess: () => {
      setNotice('Delegation revoked.')
      void queryClient.invalidateQueries({ queryKey: ['delegations'] })
    },
    onError: (err) =>
      setError(err instanceof ApiError ? err.message : 'Could not revoke the delegation.'),
  })

  function onCreate(event: FormEvent) {
    event.preventDefault()
    setError(null)
    setNotice(null)

    if (!delegateUserId) {
      setError('Choose the colleague who will act for you.')
      return
    }

    if (!startsOn || !endsOn) {
      setError('Choose the first and last day of the delegation.')
      return
    }

    if (endsOn < startsOn) {
      setError('The end date must be on or after the start date.')
      return
    }

    create.mutate({
      delegateUserId,
      role: role || null,
      startsOn,
      endsOn,
      reason: reason.trim() || null,
    })
  }

  if (mineQuery.isPending) {
    return <LoadingBlock label="Loading delegations…" />
  }

  if (mineQuery.isError) {
    return (
      <ErrorState
        message={
          mineQuery.error instanceof ApiError
            ? mineQuery.error.message
            : 'Could not load delegations.'
        }
      />
    )
  }

  const delegations = mineQuery.data ?? []
  const given = delegations.filter((delegation) => delegation.delegatorUserId === user?.id)
  const received = delegations.filter((delegation) => delegation.delegateUserId === user?.id)

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-semibold text-slate-900">Approval delegation</h1>
        <p className="mt-1 max-w-3xl text-sm text-slate-600">
          Name a colleague to approve on your behalf while you are away. The colleague must already
          hold the role the approval step needs, and every decision taken under a delegation is
          recorded against both people.
        </p>
      </div>

      {notice ? (
        <div role="status" className="rounded-2xl border border-emerald-200 bg-emerald-50 p-4 text-sm text-emerald-800">
          {notice}
        </div>
      ) : null}
      {error ? (
        <div role="alert">
          <ErrorState message={error} />
        </div>
      ) : null}

      <form onSubmit={onCreate} className="rounded-2xl border border-slate-200 bg-white/80 p-6">
        <h2 className="text-lg font-medium text-slate-900">Delegate my approvals</h2>
        <div className="mt-4 grid gap-4 md:grid-cols-5">
          <label className="block text-sm font-medium text-slate-700 md:col-span-2">
            Delegate to
            <select
              className={inputClass}
              value={delegateUserId}
              onChange={(event) => {
                setDelegateUserId(event.target.value)
                setRole('')
              }}
            >
              <option value="">Choose a colleague</option>
              {(candidatesQuery.data ?? []).map((candidate) => (
                <option key={candidate.id} value={candidate.id}>
                  {candidate.name} — {candidate.roles.join(', ') || 'no role'}
                </option>
              ))}
            </select>
            {candidatesQuery.data?.length === 0 ? (
              <span className="mt-1 block text-xs text-slate-500">
                Nobody else holds an approval role you can delegate.
              </span>
            ) : null}
          </label>
          <label className="block text-sm font-medium text-slate-700">
            Limit to role
            <select
              className={inputClass}
              value={role}
              onChange={(event) => setRole(event.target.value)}
            >
              <option value="">Any role I hold</option>
              {(selected?.roles ?? []).map((candidateRole) => (
                <option key={candidateRole} value={candidateRole}>
                  {candidateRole}
                </option>
              ))}
            </select>
          </label>
          <label className="block text-sm font-medium text-slate-700">
            From
            <input
              type="date"
              className={inputClass}
              value={startsOn}
              onChange={(event) => setStartsOn(event.target.value)}
            />
          </label>
          <label className="block text-sm font-medium text-slate-700">
            To
            <input
              type="date"
              className={inputClass}
              value={endsOn}
              onChange={(event) => setEndsOn(event.target.value)}
            />
          </label>
        </div>

        <label className="mt-4 block text-sm font-medium text-slate-700">
          Reason (optional)
          <input
            className={inputClass}
            value={reason}
            onChange={(event) => setReason(event.target.value)}
            placeholder="Annual leave — reachable on mobile for urgent items"
          />
        </label>

        <button
          type="submit"
          disabled={create.isPending}
          className="mt-5 rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-60"
        >
          {create.isPending ? 'Saving…' : 'Create delegation'}
        </button>
      </form>

      <DelegationList
        title="Delegations I gave"
        emptyLabel="You have not delegated any approvals."
        rows={given}
        onToggle={(input) => toggle.mutate(input)}
        onRevoke={(id) => remove.mutate(id)}
        pending={toggle.isPending || remove.isPending}
      />

      <DelegationList
        title="Delegations I received"
        emptyLabel="Nobody has delegated approvals to you."
        rows={received}
        onToggle={(input) => toggle.mutate(input)}
        onRevoke={(id) => remove.mutate(id)}
        pending={toggle.isPending || remove.isPending}
        readOnly
      />
    </div>
  )
}

type DelegationListProps = {
  title: string
  emptyLabel: string
  rows: import('../../types/delegations').ApprovalDelegation[]
  readOnly?: boolean
  pending: boolean
  onToggle: (input: {
    id: string
    isActive: boolean
    startsOn: string
    endsOn: string
    reason: string | null
  }) => void
  onRevoke: (id: string) => void
}

function DelegationList({
  title,
  emptyLabel,
  rows,
  readOnly,
  pending,
  onToggle,
  onRevoke,
}: DelegationListProps) {
  return (
    <section className="space-y-3">
      <h2 className="text-lg font-medium text-slate-900">{title}</h2>
      {rows.length === 0 ? (
        <EmptyState title="Nothing here yet" description={emptyLabel} />
      ) : (
        <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white/80">
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th className="px-4 py-3">Delegator</th>
                  <th className="px-4 py-3">Delegate</th>
                  <th className="px-4 py-3">Role limit</th>
                  <th className="px-4 py-3">Period</th>
                  <th className="px-4 py-3">Status</th>
                  <th className="px-4 py-3 text-right">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {rows.map((delegation) => (
                  <tr key={delegation.id} className="hover:bg-sky-50/60">
                    <td className="px-4 py-3 font-medium text-slate-900">{delegation.delegatorName}</td>
                    <td className="px-4 py-3">{delegation.delegateName}</td>
                    <td className="px-4 py-3">{delegation.role ?? 'Any role'}</td>
                    <td className="px-4 py-3">
                      {formatDate(delegation.startsOn)} → {formatDate(delegation.endsOn)}
                    </td>
                    <td className="px-4 py-3">
                      {delegation.isCurrentlyEffective ? (
                        <span className="rounded-full bg-emerald-100 px-2 py-0.5 text-xs font-medium text-emerald-800">
                          Active now
                        </span>
                      ) : delegation.isActive ? (
                        <span className="rounded-full bg-slate-200 px-2 py-0.5 text-xs font-medium text-slate-700">
                          Scheduled / expired
                        </span>
                      ) : (
                        <span className="rounded-full bg-rose-100 px-2 py-0.5 text-xs font-medium text-rose-800">
                          Disabled
                        </span>
                      )}
                    </td>
                    <td className="px-4 py-3 text-right">
                      {readOnly ? (
                        <span className="text-xs text-slate-500">View only</span>
                      ) : (
                        <div className="flex justify-end gap-2">
                          <button
                            type="button"
                            disabled={pending}
                            onClick={() =>
                              onToggle({
                                id: delegation.id,
                                isActive: !delegation.isActive,
                                startsOn: delegation.startsOn,
                                endsOn: delegation.endsOn,
                                reason: delegation.reason,
                              })
                            }
                            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-60"
                          >
                            {delegation.isActive ? 'Disable' : 'Enable'}
                          </button>
                          <button
                            type="button"
                            disabled={pending}
                            onClick={() => onRevoke(delegation.id)}
                            className="rounded-lg border border-rose-200 bg-white px-3 py-1.5 text-xs font-medium text-rose-700 hover:bg-rose-50 disabled:opacity-60"
                          >
                            Revoke
                          </button>
                        </div>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </section>
  )
}
