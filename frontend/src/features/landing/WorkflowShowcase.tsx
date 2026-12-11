import { useEffect, useState } from 'react'
import { Icon } from './icons'

type Step = {
  label: string
  icon: 'file' | 'check' | 'search' | 'cart' | 'package' | 'banknote'
  doc: string
  title: string
  amount: string
  status: string
  role: string
  meta: [string, string][]
  done: string
  next: string
  guardrail: string
}

const steps: Step[] = [
  {
    label: 'Request',
    icon: 'file',
    doc: 'PR-2026-000006',
    title: 'Design workstation upgrade',
    amount: '₹45,000',
    status: 'Submitted',
    role: 'Dana Reed · Requester',
    meta: [
      ['Department', 'Design'],
      ['Needed by', '24 Dec 2026'],
      ['Line items', '3 rendering workstations'],
    ],
    done: 'Budget and delivery date checked at submit.',
    next: 'Routes to the department manager',
    guardrail: 'No request enters the queue without a department and a budget line.',
  },
  {
    label: 'Approve',
    icon: 'check',
    doc: 'Step 1 of 2',
    title: 'Approval routed by amount',
    amount: '₹45,000',
    status: 'Pending',
    role: 'Morgan Lee · Department Manager',
    meta: [
      ['Rule', 'Elevated · ₹25,001–₹1,00,000'],
      ['Step 1', 'Department Manager'],
      ['Step 2', 'Admin sign-off'],
    ],
    done: 'Rule chosen from the request total and currency.',
    next: 'Sends the next step to Admin',
    guardrail: 'Approvers see only requests waiting at their own step.',
  },
  {
    label: 'Source',
    icon: 'search',
    doc: 'RFQ-2026-0006',
    title: 'Three quotes, one comparison',
    amount: '₹34,170',
    status: 'Compared',
    role: 'Priya Nair · Procurement',
    meta: [
      ['Quotes', '3 received'],
      ['Lowest total', 'Salunkhe Global'],
      ['Delivery', '6 days'],
    ],
    done: 'Totals and ranking calculated server-side.',
    next: 'Selection becomes a purchase order',
    guardrail: 'The AI note is advisory. A procurement officer confirms the selection.',
  },
  {
    label: 'Order',
    icon: 'cart',
    doc: 'PO-2026-0002',
    title: 'Order issued to the supplier',
    amount: '₹34,170',
    status: 'Issued',
    role: 'Priya Nair · Procurement',
    meta: [
      ['Vendor', 'Salunkhe Global'],
      ['Payment terms', 'Cheque · 30 days'],
      ['Revision', '1'],
    ],
    done: 'Order locked to the selected quotation.',
    next: 'Delivery is received against this order',
    guardrail: 'Every revision keeps the old version and the reason.',
  },
  {
    label: 'Receive',
    icon: 'package',
    doc: 'GRN-2026-0003',
    title: '20 of 20 units accepted',
    amount: '20 units',
    status: 'Received',
    role: 'Procurement · Goods receipt',
    meta: [
      ['Delivered', '19 Dec 2026'],
      ['Damaged', '0'],
      ['Rejected', '0'],
    ],
    done: 'Accepted quantity written onto the order line.',
    next: 'The invoice can now be matched',
    guardrail: 'Only accepted units count toward a three-way match.',
  },
  {
    label: 'Match',
    icon: 'banknote',
    doc: 'INV-2026-0002',
    title: 'Invoice matched and paid',
    amount: '₹34,170',
    status: 'Paid',
    role: 'Farah Khan · Finance',
    meta: [
      ['Order total', '₹34,170'],
      ['Invoice total', '₹34,170'],
      ['Remaining', '₹0'],
    ],
    done: 'Order, receipt and invoice compared line by line.',
    next: 'Payment recorded with a reference',
    guardrail: 'A mismatch blocks approval until finance resolves it.',
  },
]

export function WorkflowShowcase() {
  const [active, setActive] = useState(0)
  const [playing, setPlaying] = useState(true)

  useEffect(() => {
    if (!playing) return
    const timer = window.setInterval(() => {
      setActive((current) => (current + 1) % steps.length)
    }, 4200)
    return () => window.clearInterval(timer)
  }, [playing])

  const step = steps[active]

  return (
    <div className="relative w-full">
      <div
        aria-hidden="true"
        className="absolute -inset-4 -z-10 rounded-[36px] bg-gradient-to-br from-[#0b2b3c]/10 via-white/0 to-[#f1d29a]/50 blur-2xl"
      />
      <div className="overflow-hidden rounded-[28px] border border-slate-200/90 bg-white shadow-[0_30px_80px_-32px_rgba(9,45,66,0.45)]">
        <div className="flex items-center justify-between gap-3 border-b border-slate-100 px-4 py-3">
          <div className="flex items-center gap-2.5">
            <span className="relative flex h-2.5 w-2.5">
              <span className="absolute inline-flex h-full w-full animate-ping rounded-full bg-emerald-400 opacity-70" />
              <span className="relative inline-flex h-2.5 w-2.5 rounded-full bg-emerald-500" />
            </span>
            <p className="text-xs font-semibold uppercase tracking-[0.14em] text-slate-500">
              Live workspace
            </p>
            <span className="rounded-full bg-slate-100 px-2 py-0.5 text-[11px] font-medium text-slate-600">
              Demo company
            </span>
          </div>
          <button
            type="button"
            onClick={() => setPlaying((value) => !value)}
            aria-label={playing ? 'Pause the workflow animation' : 'Play the workflow animation'}
            className="flex h-7 w-7 items-center justify-center rounded-full border border-slate-200 text-slate-500 transition hover:border-slate-300 hover:text-slate-800"
          >
            <Icon name={playing ? 'pause' : 'play'} className="h-3.5 w-3.5" />
          </button>
        </div>

        <div className="px-3 pt-4 sm:px-4">
          <div className="relative">
            <div className="absolute left-[7%] right-[7%] top-[17px] h-px bg-slate-200" aria-hidden="true" />
            <div
              className="absolute left-[7%] top-[17px] h-px bg-sky-600 transition-all duration-500"
              style={{ width: `${(active / (steps.length - 1)) * 86}%` }}
              aria-hidden="true"
            />
            <ol className="relative grid grid-cols-6 gap-0.5">
              {steps.map((item, index) => {
                const isActive = index === active
                const isDone = index < active
                return (
                  <li key={item.label}>
                    <button
                      type="button"
                      onClick={() => {
                        setActive(index)
                        setPlaying(false)
                      }}
                      aria-current={isActive ? 'step' : undefined}
                      className="group flex w-full flex-col items-center gap-1.5"
                    >
                      <span
                        className={`flex h-9 w-9 items-center justify-center rounded-full border text-[11px] transition ${
                          isActive
                            ? 'border-sky-600 bg-sky-600 text-white shadow-[0_0_0_4px_rgba(2,132,199,0.14)]'
                            : isDone
                              ? 'border-[#0b2b3c]/20 bg-[#0b2b3c]/[0.06] text-[#0b2b3c]'
                              : 'border-slate-200 bg-white text-slate-400 group-hover:border-slate-300'
                        }`}
                      >
                        <Icon name={isDone ? 'check' : item.icon} className="h-4 w-4" />
                      </span>
                      <span
                        className={`text-[10px] font-medium tracking-wide sm:text-[11px] ${
                          isActive ? 'text-slate-900' : 'text-slate-400'
                        }`}
                      >
                        {item.label}
                      </span>
                    </button>
                  </li>
                )
              })}
            </ol>
          </div>
        </div>

        <div className="m-3 mt-4 rounded-2xl border border-slate-200/80 bg-slate-50/70 p-4 sm:m-4">
          <div className="flex items-start justify-between gap-3">
            <div>
              <p className="font-mono text-[11px] uppercase tracking-wide text-slate-500">{step.doc}</p>
              <p className="mt-1 text-[15px] font-semibold leading-snug text-slate-900">{step.title}</p>
              <p className="mt-0.5 text-xs text-slate-500">{step.role}</p>
            </div>
            <div className="text-right">
              <p className="text-lg font-semibold tracking-tight text-slate-900">{step.amount}</p>
              <span
                className={`mt-1 inline-flex rounded-full px-2 py-0.5 text-[11px] font-medium ${
                  step.status === 'Pending'
                    ? 'bg-amber-100 text-amber-800'
                    : 'bg-emerald-100 text-emerald-800'
                }`}
              >
                {step.status}
              </span>
            </div>
          </div>

          <dl className="mt-4 grid grid-cols-3 gap-2">
            {step.meta.map(([term, value]) => (
              <div key={term} className="rounded-xl border border-slate-200/80 bg-white px-2.5 py-2">
                <dt className="text-[10px] uppercase tracking-wide text-slate-400">{term}</dt>
                <dd className="mt-0.5 truncate text-[11px] font-medium text-slate-800">{value}</dd>
              </div>
            ))}
          </dl>

          <ul className="mt-3 space-y-1.5">
            <li className="flex items-start gap-1.5 text-[11px] leading-relaxed text-slate-600">
              <Icon name="check" className="mt-0.5 h-3.5 w-3.5 shrink-0 text-emerald-600" />
              {step.done}
            </li>
            <li className="flex items-start gap-1.5 text-[11px] leading-relaxed text-slate-600">
              <Icon name="arrow-right" className="mt-0.5 h-3.5 w-3.5 shrink-0 text-sky-600" />
              {step.next}
            </li>
          </ul>
        </div>

        <div className="flex items-center justify-between gap-3 border-t border-slate-100 px-4 py-3">
          <p className="flex items-start gap-1.5 text-[11px] leading-snug text-slate-500">
            <Icon name="shield" className="mt-0.5 h-3.5 w-3.5 shrink-0 text-slate-400" />
            {step.guardrail}
          </p>
          <button
            type="button"
            onClick={() => {
              setActive((current) => (current + 1) % steps.length)
              setPlaying(false)
            }}
            className="shrink-0 rounded-full border border-slate-200 bg-white px-3 py-1 text-[11px] font-medium text-slate-700 transition hover:border-[#0b2b3c]/30 hover:text-[#0b2b3c]"
          >
            Next step
          </button>
        </div>
      </div>
    </div>
  )
}
