import { formatDateTime, humanize, formatMoney } from '../lib/format'
import { StatusBadge } from './StatusBadge'
import type { ApprovalTimeline as ApprovalTimelineType } from '../types/procurement'

const STEP_DOT: Record<string, string> = {
  Approved: 'bg-emerald-500',
  Rejected: 'bg-rose-500',
  ChangesRequested: 'bg-orange-500',
  AwaitingDecision: 'bg-amber-500',
  Completed: 'bg-emerald-500',
  Pending: 'bg-slate-300',
}

export function ApprovalTimeline({
  timeline,
  currencyCode,
}: {
  timeline: ApprovalTimelineType
  currencyCode: string
}) {
  return (
    <section className="rounded-2xl border border-slate-200 bg-white/80 p-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="text-lg font-medium text-slate-900">Approval workflow</h2>
        <StatusBadge status={timeline.status} />
      </div>

      <ol className="mt-5 space-y-4">
        {timeline.steps.map((step) => (
          <li key={step.stepNumber} className="flex gap-4">
            <div className="flex flex-col items-center">
              <span
                className={`mt-1 h-3 w-3 rounded-full ${STEP_DOT[step.status] ?? 'bg-slate-300'}`}
              />
              <span className="mt-1 w-px flex-1 bg-slate-200" />
            </div>
            <div className="pb-4">
              <p className="text-sm font-medium text-slate-900">
                Step {step.stepNumber} · {humanize(step.requiredRole)}
              </p>
              <p className="mt-0.5 text-sm text-slate-600">
                {step.status === 'AwaitingDecision'
                  ? 'Awaiting decision'
                  : step.status === 'Pending'
                    ? 'Not started'
                    : humanize(step.status)}
                {step.maximumApproverAmount != null
                  ? ` · limit ${formatMoney(step.maximumApproverAmount, currencyCode)}`
                  : ''}
              </p>
              {step.decidedByName ? (
                <p className="mt-1 text-sm text-slate-500">
                  {step.decidedByName} · {formatDateTime(step.decidedAtUtc)}
                </p>
              ) : null}
              {step.comments ? (
                <p className="mt-1 text-sm text-slate-600">“{step.comments}”</p>
              ) : null}
            </div>
          </li>
        ))}
      </ol>
    </section>
  )
}
