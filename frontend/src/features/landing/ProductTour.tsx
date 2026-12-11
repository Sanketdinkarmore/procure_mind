import { useEffect, useState } from 'react'
import { Icon } from './icons'

export type TourSlide = {
  step: string
  role: string
  title: string
  caption: string
  bullets: [string, string]
  image: string
  url: string
}

export const tourSlides: TourSlide[] = [
  {
    step: 'Request',
    role: 'Requester',
    title: 'A request anyone can raise',
    caption:
      'Dana asks for networking equipment. The request carries line items, a budget check, a delivery date and a full status history from draft to approval.',
    bullets: [
      'Department, priority and estimated total are checked on submit.',
      'Every status change keeps the actor, time and reason.',
    ],
    image: '/tour/02-request.png',
    url: 'app.procuremind.ai/purchase-requests/PR-2026-000004',
  },
  {
    step: 'Approve',
    role: 'Department Manager',
    title: 'Approvals routed by amount',
    caption:
      'Amount bands decide who must sign. A ₹45,000 request goes to the department manager first, then to Admin. No one chases an email thread.',
    bullets: [
      'Rules are editable by an administrator, in each currency.',
      'Changes apply to new submissions only, so running approvals stay stable.',
    ],
    image: '/tour/03-rules.png',
    url: 'app.procuremind.ai/admin/approval-rules',
  },
  {
    step: 'Source',
    role: 'Procurement Officer',
    title: 'Three quotes, side by side',
    caption:
      'An RFQ goes to invited suppliers. Quotations land in one comparison with deterministic totals, a ranking and a clear AI note — never an automatic decision.',
    bullets: [
      'Missing quantities are flagged, not guessed.',
      'A procurement officer confirms the selected vendor.',
    ],
    image: '/tour/04-sourcing.png',
    url: 'app.procuremind.ai/quotation-comparison/RFQ-2026-0006',
  },
  {
    step: 'Order',
    role: 'Procurement Officer',
    title: 'The order keeps its context',
    caption:
      'The selection becomes a purchase order with the vendor, payment terms and quoted lines attached. Revisions keep the previous version and the reason.',
    bullets: [
      'Request, RFQ, quotation and selection stay linked.',
      'Orders download as a clean PDF for the supplier.',
    ],
    image: '/tour/05-order.png',
    url: 'app.procuremind.ai/purchase-orders/PO-2026-0002',
  },
  {
    step: 'Receive',
    role: 'Procurement Officer',
    title: 'Receipts record what actually arrived',
    caption:
      'Receiving happens against the order line: ordered, previously received, received, damaged, rejected and accepted. Partial deliveries are normal, not an exception.',
    bullets: [
      'Only accepted units count toward the match.',
      'Delivery notes and photos attach to the receipt.',
    ],
    image: '/tour/06-receipts.png',
    url: 'app.procuremind.ai/goods-receipts',
  },
  {
    step: 'Match',
    role: 'Finance Officer',
    title: 'Three-way match before payment',
    caption:
      'Invoice extraction compares order, accepted goods and invoice line by line. Matched invoices can be approved; mismatches block payment with the evidence shown.',
    bullets: [
      'Totals and tax are recalculated on the server.',
      'Discrepancies carry expected value, actual value and severity.',
    ],
    image: '/tour/07-invoice-detail.png',
    url: 'app.procuremind.ai/invoices/INV-2026-0002',
  },
  {
    step: 'Pay',
    role: 'Finance Officer',
    title: 'Payments with a reference',
    caption:
      'Each payment is recorded against the invoice with a reference, date, method and amount. Remaining balance updates immediately, and aging shows what is overdue.',
    bullets: [
      'Payment records are tracked, not transferred — no bank integration.',
      'Finance-only routes: payments and payables sit behind a role check.',
    ],
    image: '/tour/08-payments.png',
    url: 'app.procuremind.ai/payments',
  },
  {
    step: 'Report',
    role: 'Admin · Finance',
    title: 'Spend, vendors and discrepancies',
    caption:
      'Reports show ordered, billed, paid and outstanding totals, monthly trend, vendor share and invoice discrepancies. Export the filtered view to CSV or PDF.',
    bullets: [
      'Report access is limited to finance, procurement, managers and admins.',
      'Totals stay in their own currency — no silent conversion.',
    ],
    image: '/tour/09-reports.png',
    url: 'app.procuremind.ai/reports',
  },
]

export function ProductTour({
  active,
  onChange,
}: {
  active: number
  onChange: (index: number) => void
}) {
  const [playing, setPlaying] = useState(false)
  const slide = tourSlides[active] ?? tourSlides[0]

  useEffect(() => {
    if (!playing) return
    const timer = window.setInterval(() => {
      onChange((active + 1) % tourSlides.length)
    }, 5000)
    return () => window.clearInterval(timer)
  }, [playing, active, onChange])

  return (
    <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_240px]">
      <div className="min-w-0">
        <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-[0_30px_70px_-40px_rgba(9,45,66,0.5)]">
          <div className="flex items-center gap-3 border-b border-slate-100 bg-slate-50/80 px-3 py-2.5">
            <div className="flex gap-1.5" aria-hidden="true">
              <span className="h-2.5 w-2.5 rounded-full bg-rose-300" />
              <span className="h-2.5 w-2.5 rounded-full bg-amber-300" />
              <span className="h-2.5 w-2.5 rounded-full bg-emerald-300" />
            </div>
            <div className="min-w-0 flex-1 truncate rounded-md border border-slate-200 bg-white px-2.5 py-1 text-[11px] text-slate-500">
              {slide.url}
            </div>
            <span className="hidden rounded-full bg-[#0b2b3c]/[0.07] px-2 py-0.5 text-[10px] font-semibold uppercase tracking-wide text-[#0b2b3c] sm:inline">
              Live screen
            </span>
          </div>
          <div className="bg-slate-100">
            <img
              key={slide.image}
              src={slide.image}
              alt={`${slide.title} screen from the ProcureMind demo workspace`}
              className="aspect-[16/10] w-full object-cover object-top"
              loading="lazy"
            />
          </div>
        </div>

        <div className="mt-4 flex flex-wrap items-center justify-between gap-3">
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => {
                setPlaying(false)
                onChange((active - 1 + tourSlides.length) % tourSlides.length)
              }}
              className="flex h-9 w-9 items-center justify-center rounded-full border border-slate-300 bg-white text-slate-600 transition hover:border-[#0b2b3c]/40 hover:text-[#0b2b3c]"
              aria-label="Previous screen"
            >
              <Icon name="chevron-left" className="h-4 w-4" />
            </button>
            <button
              type="button"
              onClick={() => {
                setPlaying(false)
                onChange((active + 1) % tourSlides.length)
              }}
              className="flex h-9 w-9 items-center justify-center rounded-full border border-slate-300 bg-white text-slate-600 transition hover:border-[#0b2b3c]/40 hover:text-[#0b2b3c]"
              aria-label="Next screen"
            >
              <Icon name="chevron-right" className="h-4 w-4" />
            </button>
            <button
              type="button"
              onClick={() => setPlaying((value) => !value)}
              className="ml-1 inline-flex items-center gap-1.5 rounded-full bg-slate-900 px-3.5 py-2 text-xs font-medium text-white transition hover:bg-slate-800"
            >
              <Icon name={playing ? 'pause' : 'play'} className="h-3 w-3" />
              {playing ? 'Pause tour' : 'Play tour'}
            </button>
          </div>
          <div className="flex items-center gap-1.5" aria-label={`Screen ${active + 1} of ${tourSlides.length}`}>
            {tourSlides.map((item, index) => (
              <button
                key={item.step}
                type="button"
                onClick={() => {
                  setPlaying(false)
                  onChange(index)
                }}
                aria-label={`Show ${item.step} screen`}
                className={`h-1.5 rounded-full transition-all ${
                  index === active ? 'w-6 bg-[#0b2b3c]' : 'w-1.5 bg-slate-300 hover:bg-slate-400'
                }`}
              />
            ))}
            <span className="ml-2 text-[11px] tabular-nums text-slate-500">
              {active + 1} / {tourSlides.length}
            </span>
          </div>
        </div>

        <div className="mt-5 rounded-2xl border border-slate-200 bg-white p-5">
          <div className="flex flex-wrap items-center gap-2">
            <span className="rounded-full bg-[#0b2b3c]/[0.07] px-2.5 py-1 text-[11px] font-semibold uppercase tracking-wide text-[#0b2b3c]">
              {slide.step}
            </span>
            <span className="rounded-full border border-slate-200 px-2.5 py-1 text-[11px] font-medium text-slate-600">
              {slide.role}
            </span>
          </div>
          <h3 className="mt-3 text-xl font-semibold tracking-tight text-slate-900">{slide.title}</h3>
          <p className="mt-2 text-sm leading-relaxed text-slate-600">{slide.caption}</p>
          <ul className="mt-3 grid gap-2 sm:grid-cols-2">
            {slide.bullets.map((bullet) => (
              <li key={bullet} className="flex items-start gap-2 text-xs leading-relaxed text-slate-600">
                <Icon name="check" className="mt-0.5 h-3.5 w-3.5 shrink-0 text-emerald-600" />
                {bullet}
              </li>
            ))}
          </ul>
        </div>
      </div>

      <ol className="flex gap-2 overflow-x-auto pb-1 lg:flex-col lg:overflow-visible lg:pb-0">
        {tourSlides.map((item, index) => {
          const isActive = index === active
          return (
            <li key={item.step} className="shrink-0 lg:shrink">
              <button
                type="button"
                onClick={() => {
                  setPlaying(false)
                  onChange(index)
                }}
                aria-current={isActive ? 'true' : undefined}
                className={`flex w-44 items-start gap-2.5 rounded-xl border px-3 py-2.5 text-left transition lg:w-full ${
                  isActive
                    ? 'border-[#0b2b3c]/30 bg-[#0b2b3c]/[0.05] shadow-sm'
                    : 'border-slate-200 bg-white hover:border-slate-300'
                }`}
              >
                <span
                  className={`mt-0.5 flex h-5 w-5 shrink-0 items-center justify-center rounded-full text-[10px] font-semibold ${
                    isActive ? 'bg-[#0b2b3c] text-white' : 'bg-slate-100 text-slate-500'
                  }`}
                >
                  {index + 1}
                </span>
                <span className="min-w-0">
                  <span
                    className={`block text-xs font-semibold ${isActive ? 'text-[#0b2b3c]' : 'text-slate-800'}`}
                  >
                    {item.step}
                  </span>
                  <span className="mt-0.5 block truncate text-[10px] uppercase tracking-wide text-slate-400">
                    {item.role}
                  </span>
                </span>
              </button>
            </li>
          )
        })}
      </ol>
    </div>
  )
}
