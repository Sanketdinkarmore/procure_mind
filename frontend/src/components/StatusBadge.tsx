import { humanize } from '../lib/format'

const STATUS_STYLES: Record<string, string> = {
  DRAFT: 'bg-slate-100 text-slate-700',
  SUBMITTED: 'bg-sky-100 text-sky-800',
  PENDING_APPROVAL: 'bg-amber-100 text-amber-900',
  CHANGES_REQUESTED: 'bg-orange-100 text-orange-900',
  APPROVED: 'bg-emerald-100 text-emerald-800',
  REJECTED: 'bg-rose-100 text-rose-800',
  CANCELLED: 'bg-slate-200 text-slate-600',
  IN_SOURCING: 'bg-indigo-100 text-indigo-800',
  ISSUED: 'bg-sky-100 text-sky-800',
  PARTIALLY_RECEIVED: 'bg-amber-100 text-amber-900',
  FULLY_RECEIVED: 'bg-emerald-200 text-emerald-900',
  CLOSED: 'bg-slate-200 text-slate-700',
  COMPLETED: 'bg-emerald-200 text-emerald-900',
  PENDING: 'bg-amber-100 text-amber-900',
  UPLOADED: 'bg-slate-100 text-slate-700',
  PROCESSING: 'bg-sky-100 text-sky-800',
  NEEDS_REVIEW: 'bg-amber-100 text-amber-900',
  MATCHED: 'bg-emerald-100 text-emerald-800',
  DISCREPANCY: 'bg-rose-100 text-rose-800',
  PENDING_FINANCE_APPROVAL: 'bg-amber-100 text-amber-900',
  APPROVED_FOR_PAYMENT: 'bg-emerald-200 text-emerald-900',
  PARTIALLY_PAID: 'bg-amber-200 text-amber-900',
  PAID: 'bg-emerald-200 text-emerald-900',
}

const PRIORITY_STYLES: Record<string, string> = {
  LOW: 'bg-slate-100 text-slate-600',
  NORMAL: 'bg-sky-100 text-sky-800',
  HIGH: 'bg-amber-100 text-amber-900',
  URGENT: 'bg-rose-100 text-rose-800',
}

export function StatusBadge({ status }: { status: string }) {
  return (
    <span
      className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-medium ${
        STATUS_STYLES[status] ?? 'bg-slate-100 text-slate-700'
      }`}
    >
      {humanize(status)}
    </span>
  )
}

export function PriorityBadge({ priority }: { priority: string }) {
  return (
    <span
      className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-medium ${
        PRIORITY_STYLES[priority] ?? 'bg-slate-100 text-slate-600'
      }`}
    >
      {humanize(priority)}
    </span>
  )
}
