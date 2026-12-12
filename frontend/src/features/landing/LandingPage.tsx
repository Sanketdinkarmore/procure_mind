import { useCallback, useState } from 'react'
import { Link } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { Icon, BrandMark } from './icons'
import { ProductTour } from './ProductTour'
import { WorkflowShowcase } from './WorkflowShowcase'

const navLinks = [
  { href: '#workflow', label: 'Workflow' },
  { href: '#tour', label: 'Product tour' },
  { href: '#roles', label: 'Roles' },
  { href: '#assistant', label: 'AI assistant' },
]

const proofPoints = [
  {
    icon: 'sparkles' as const,
    title: 'AI-powered document intelligence',
    body: 'Quotes and invoices read into clean fields, ready to check.',
  },
  {
    icon: 'chart' as const,
    title: 'Intelligent vendor comparison',
    body: 'Quotes ranked side by side on price, delivery and terms.',
  },
  {
    icon: 'check' as const,
    title: 'Automated three-way invoice matching',
    body: 'Order, receipt and invoice compared before payment.',
  },
]

const gaps = [
  {
    title: 'Requests live in inboxes',
    body: 'Someone asks for equipment in chat. The price, the budget and the approval disappear into a thread.',
    fix: 'A structured request with items, budget and status.',
  },
  {
    title: 'Approvals chase people',
    body: 'Finance learns about the spend after the order is placed. Nobody knows which step is stuck.',
    fix: 'Rules route each amount to the right role, in order.',
  },
  {
    title: 'Invoices arrive without context',
    body: 'A PDF lands in accounts payable. The order, the delivery and the accepted quantity sit somewhere else.',
    fix: 'Order, receipt and invoice compared before payment.',
  },
]

const workflowSteps = [
  {
    label: 'Request',
    subtitle: 'Anyone can raise a need',
    icon: 'file' as const,
    who: 'Requester',
    body: 'A purchase request carries the items, quantities, estimated prices, delivery date and business reason. The requester sees the status at every point.',
    system: 'Checks the department, the budget line and the required fields before the request enters the queue.',
    guardrail: 'A request cannot skip approval because a field is missing.',
    tags: ['Line items', 'Budget check', 'Status history'],
  },
  {
    label: 'Approve',
    subtitle: 'The right person, in order',
    icon: 'check' as const,
    who: 'Department Manager, then Admin',
    body: 'Amount bands decide the approval path. Approvers see only requests waiting at their own step, with the full context and history.',
    system: 'Applies the active rule for the request total and currency, then runs each step in sequence.',
    guardrail: 'Approval rules apply to new submissions only, so work in progress does not change under someone.',
    tags: ['Amount bands', 'Delegation', 'Decision notes'],
  },
  {
    label: 'Source',
    subtitle: 'Quotes you can compare',
    icon: 'search' as const,
    who: 'Procurement Officer',
    body: 'Send an RFQ to invited suppliers, receive quotations, and compare them line by line with delivery, warranty and payment terms in view.',
    system: 'Calculates totals and a deterministic ranking. Flags missing quantities instead of guessing them.',
    guardrail: 'The AI note is advisory. A procurement officer confirms the vendor selection.',
    tags: ['RFQ', 'Comparison', 'Vendor selection'],
  },
  {
    label: 'Order',
    subtitle: 'A complete purchase order',
    icon: 'cart' as const,
    who: 'Procurement Officer',
    body: 'Turn the selected quote into a purchase order with the vendor, quoted lines, payment terms and expected delivery. Download a clean PDF or send it.',
    system: 'Keeps the request, RFQ, quotation and selection linked to the order, and records every revision.',
    guardrail: 'A revision never overwrites the version a supplier already received.',
    tags: ['PO revisions', 'Supplier email', 'PDF'],
  },
  {
    label: 'Receive',
    subtitle: 'What actually arrived',
    icon: 'package' as const,
    who: 'Procurement Officer',
    body: 'Record deliveries against the order line: ordered, previously received, received, damaged, rejected and accepted. Partial deliveries are normal.',
    system: 'Writes accepted quantities onto the order so the invoice can be matched against real goods.',
    guardrail: 'Damaged or rejected units never count toward a match.',
    tags: ['Partial receipt', 'Damaged units', 'Delivery notes'],
  },
  {
    label: 'Match & pay',
    subtitle: 'Evidence before money moves',
    icon: 'banknote' as const,
    who: 'Finance Officer',
    body: 'Invoice extraction reads the document. Three-way matching compares the order, the accepted goods and the invoice, then shows every difference.',
    system: 'Recomputes totals and tax, blocks mismatches, records payments with a reference and updates aging.',
    guardrail: 'Finance routes sit behind a role check. Payment is recorded, not transferred automatically.',
    tags: ['AI extraction', 'Discrepancies', 'Payables aging'],
  },
]

const features = [
  {
    icon: 'file' as const,
    title: 'Purchase requests',
    body: 'Items, priorities, delivery dates and justification in one place, with a status history the requester can read.',
  },
  {
    icon: 'check' as const,
    title: 'Approval rules',
    body: 'Editable amount bands and ordered steps per currency. Delegations cover holidays and handovers.',
  },
  {
    icon: 'search' as const,
    title: 'RFQs & comparison',
    body: 'Invite suppliers, collect quotes and compare totals, delivery and warranty without a spreadsheet.',
  },
  {
    icon: 'package' as const,
    title: 'Orders & receipts',
    body: 'Revisions, supplier communication, PDF orders and receipts that record damaged or rejected units.',
  },
  {
    icon: 'receipt' as const,
    title: 'Invoice matching',
    body: 'Document upload, AI extraction and a line-by-line three-way match with discrepancy evidence.',
  },
  {
    icon: 'banknote' as const,
    title: 'Payments & payables',
    body: 'Payment register, remaining balances and an aging view of what is due, overdue or unapplied.',
  },
  {
    icon: 'chart' as const,
    title: 'Reports & scorecards',
    body: 'Ordered, billed, paid and outstanding totals, monthly trend, vendor share and CSV or PDF export.',
  },
  {
    icon: 'sparkles' as const,
    title: 'AI assistant',
    body: 'Ask about requests, orders and spend in plain language. Answers respect the signed-in role.',
  },
]

const roles = [
  {
    name: 'Requester',
    tint: 'bg-[#0b2b3c]/[0.06] text-[#0b2b3c] border-[#0b2b3c]/20',
    body: 'Raises a need and follows it. Sees own requests, comments and decisions — nothing else.',
    points: ['Create and edit drafts', 'Track approval status', 'Read decision history'],
    tourIndex: 0,
  },
  {
    name: 'Department Manager',
    tint: 'bg-amber-50 text-amber-900 border-amber-200',
    body: 'Approves requests that wait at their step and keeps an eye on department spending.',
    points: ['Approve or reject with a reason', 'Delegate while away', 'See department requests'],
    tourIndex: 1,
  },
  {
    name: 'Procurement Officer',
    tint: 'bg-emerald-50 text-emerald-900 border-emerald-200',
    body: 'Runs suppliers and sourcing: vendors, RFQs, comparisons, orders and deliveries.',
    points: ['Vendor directory', 'RFQ and comparison', 'Orders, revisions, receipts'],
    tourIndex: 2,
  },
  {
    name: 'Finance Officer',
    tint: 'bg-violet-50 text-violet-900 border-violet-200',
    body: 'Owns invoices, matching and money. Sees the evidence before an invoice is approved.',
    points: ['Three-way match', 'Discrepancy resolution', 'Payments and aging'],
    tourIndex: 5,
  },
  {
    name: 'Administrator',
    tint: 'bg-slate-100 text-slate-800 border-slate-200',
    body: 'Sets up the company: users, departments, approval rules, budgets and the audit trail.',
    points: ['Users and roles', 'Rules and departments', 'Audit logs and AI usage'],
    tourIndex: 7,
  },
]

const assistantQuestions = [
  {
    question: 'What did we spend this month?',
    answer:
      'This month: ₹41,090 billed across 2 suppliers. ₹38,490 is paid (94% of billed) and ₹2,600 is still outstanding.',
    chips: ['Billed ₹41,090', 'Paid 94%', '2 suppliers'],
  },
  {
    question: 'Who approved the networking purchase?',
    answer:
      'PR-2026-000004 was approved by System Administrator on 2 Dec 2026, after the department step. The active rule was Elevated (₹25,001–₹1,00,000).',
    chips: ['PR-2026-000004', 'Elevated rule', '2 Dec 2026'],
  },
  {
    question: 'Are any orders still open?',
    answer:
      'No open orders. PO-2026-0001 and PO-2026-0002 are both closed — every ordered unit was received.',
    chips: ['2 orders closed', '0 open', 'Receipts complete'],
  },
  {
    question: 'Which invoice is not matched?',
    answer:
      'INV-2026-9004 is in Needs review. It arrived without a readable total, so the match could not complete. Finance can correct it or reject it.',
    chips: ['Needs review', '1 invoice', 'Finance only'],
  },
]

const faqs = [
  {
    question: 'Is this a real working product?',
    answer:
      'Yes. The screens on this page come from the running application, not a design file. The demo workspace uses fictional data so it can be shared safely.',
  },
  {
    question: 'Why is there no “Start free” sign-up?',
    answer:
      'ProcureMind is a shared workspace, not a single-user tool. An account belongs to a company, a department and a role, and an approval needs someone with the right authority. A public sign-up would create an empty, isolated space with no approver and no history. A demo company shows the real workflow in a minute.',
  },
  {
    question: 'How does a reviewer see another role?',
    answer:
      'The demo company has one account per role. Sign in as Requester, Department Manager, Procurement, Finance or Admin and the navigation, queues and actions change with the role. The product tour shows each role’s main screen without a login.',
  },
  {
    question: 'Does the AI decide anything?',
    answer:
      'No. AI reads invoices, drafts comparison notes and answers questions. Totals, rankings, approval routing and matching are deterministic and calculated on the server. A person confirms the decision.',
  },
  {
    question: 'Can I export the data?',
    answer:
      'Yes. Reports export the filtered view to CSV or PDF. Purchase orders download as PDF. Documents attached to requests, orders and receipts are kept with the record.',
  },
]

export function LandingPage() {
  const { isAuthenticated } = useAuth()
  const [tourIndex, setTourIndex] = useState(0)
  const [workflowIndex, setWorkflowIndex] = useState(0)
  const [assistantIndex, setAssistantIndex] = useState(0)

  const openTour = useCallback((index: number) => {
    setTourIndex(index)
    window.setTimeout(() => {
      document.getElementById('tour')?.scrollIntoView({ behavior: 'smooth', block: 'start' })
    }, 40)
  }, [])

  const activeWorkflow = workflowSteps[workflowIndex]
  const activeAnswer = assistantQuestions[assistantIndex]

  return (
    <div className="min-h-screen bg-[#f8f5ee] text-slate-900 antialiased">
      {/* Navigation */}
      <header className="sticky top-0 z-40 border-b border-[#a08e72]/20 bg-[#f8f5ee]/85 backdrop-blur-md">
        <div className="mx-auto flex max-w-7xl items-center justify-between gap-4 px-5 py-3.5 lg:px-8">
          <a href="#top" className="flex items-center gap-2.5">
            <BrandMark />
            <span className="leading-tight">
              <span className="block text-sm font-semibold tracking-tight text-slate-900">
                ProcureMind AI
              </span>
              <span className="hidden text-[11px] text-slate-500 sm:block">Procurement, end to end</span>
            </span>
          </a>

          <nav aria-label="Main" className="hidden items-center gap-7 text-sm text-slate-600 md:flex">
            {navLinks.map((link) => (
              <a key={link.href} href={link.href} className="transition hover:text-slate-950">
                {link.label}
              </a>
            ))}
          </nav>

          <div className="flex items-center gap-2">
            <Link
              to={isAuthenticated ? '/app' : '/login'}
              className="hidden rounded-full px-3.5 py-2 text-sm font-medium text-slate-700 transition hover:bg-white hover:text-slate-950 sm:inline-flex"
            >
              {isAuthenticated ? 'Open workspace' : 'Sign in'}
            </Link>
            <a
              href="#tour"
              className="inline-flex items-center gap-1.5 rounded-full bg-[#0b2b3c] px-4 py-2 text-sm font-medium text-white shadow-sm transition hover:bg-[#0e3a50]"
            >
              Take the tour
              <Icon name="arrow-right" className="h-3.5 w-3.5" />
            </a>
          </div>
        </div>
      </header>

      <main id="top">
        {/* Hero: the scene in a card, the introduction layered on it */}
        <section className="bg-[#f8f5ee]">
          <div className="relative isolate overflow-hidden bg-[#f8f5ee] lg:aspect-[1672/941]">
              <div className="relative lg:absolute lg:inset-0">
                <img
                  src="/hero/hero-scene.webp"
                  alt="A procurement team reviewing a request, quotes and an invoice in one workspace"
                  width={1672}
                  height={941}
                  className="block h-auto w-full lg:h-full lg:w-full lg:object-contain"
                />
                <div
                  aria-hidden="true"
                  className="pointer-events-none absolute inset-x-0 bottom-0 h-16 bg-[linear-gradient(to_top,#f8f5ee,rgba(248,245,238,0))] lg:hidden"
                />
              </div>
              <div
                aria-hidden="true"
                className="absolute inset-0 hidden bg-[linear-gradient(to_right,rgba(9,36,50,0.88)_0%,rgba(9,36,50,0.76)_26%,rgba(9,36,50,0.48)_44%,rgba(9,36,50,0.14)_62%,rgba(9,36,50,0)_76%)] lg:block"
              />

              <div className="relative px-5 pb-8 pt-6 sm:px-9 sm:pb-10 sm:pt-8 lg:absolute lg:inset-y-0 lg:left-0 lg:flex lg:w-[54%] lg:flex-col lg:justify-center lg:px-12 lg:py-0">
                <p className="text-[11px] font-semibold uppercase tracking-[0.18em] text-[#0b2b3c]/70 lg:hidden">
                  One workspace, six stages
                </p>
                <h1 className="mt-3 text-[2.05rem] font-semibold leading-[1.06] tracking-[-0.035em] text-slate-950/85 drop-shadow-none sm:text-[2.6rem] lg:text-[3rem] lg:text-[#fbf9f4] lg:drop-shadow-[0_2px_14px_rgba(9,36,50,0.45)]">
                  Procurement, from request to resolution.
                  <br />
                  <span className="relative inline-block">
                    <span className="relative z-10">Intelligently.</span>
                    <span
                      aria-hidden="true"
                      className="absolute -bottom-1 left-0 right-0 h-2.5 rounded-full bg-[#f1d29a]/80"
                    />
                  </span>
                </h1>

                <p className="mt-4 max-w-md text-[15px] leading-relaxed text-[#564c3d]/85 sm:text-base lg:text-[#f4efe3]/90 lg:drop-shadow-[0_1px_8px_rgba(9,36,50,0.5)]">
                  One intelligent workspace for purchase requests, vendor sourcing, approvals,
                  purchase orders and invoice verification. Powered by AI. Controlled by your
                  business.
                </p>

                <div className="mt-6 flex flex-col gap-3 sm:flex-row">
                  <a
                    href="#tour"
                    className="inline-flex items-center justify-center gap-2 whitespace-nowrap rounded-full bg-[#0b2b3c] px-5 py-3 text-sm font-semibold text-white shadow-[0_18px_30px_-16px_rgba(11,43,60,0.8)] transition hover:bg-[#0e3a50] lg:bg-[#f8f5ee] lg:text-[#0b2b3c] lg:shadow-[0_18px_30px_-16px_rgba(0,0,0,0.55)] lg:hover:bg-white"
                  >
                    <Icon name="play" className="h-3.5 w-3.5" />
                    Take the product tour
                  </a>
                  <a
                    href="#workflow"
                    className="inline-flex items-center justify-center gap-2 whitespace-nowrap rounded-full border border-[#d9c9ab] bg-white/70 px-5 py-3 text-sm font-semibold text-slate-800 transition hover:bg-white lg:border-white/45 lg:bg-white/10 lg:text-[#f8f5ee] lg:hover:bg-white/20"
                  >
                    Explore the workflow
                    <Icon name="arrow-right" className="h-4 w-4" />
                  </a>
                </div>
              </div>
          </div>
        </section>

        <div className="relative border-y border-[#a08e72]/15 bg-[#fbf9f4]">
          <div className="mx-auto grid max-w-7xl gap-0 px-5 sm:grid-cols-3 lg:px-8">
            {proofPoints.map((point) => (
              <div
                key={point.title}
                className="flex items-start gap-3 border-t border-[#a08e72]/15 py-5 first:border-t-0 sm:border-l sm:border-t-0 sm:px-6 sm:first:border-l-0 sm:first:pl-0 sm:last:pr-0"
              >
                <span className="mt-0.5 inline-flex h-8 w-8 shrink-0 items-center justify-center rounded-full bg-[#0b2b3c]/[0.06] text-[#0b2b3c]">
                  <Icon name={point.icon} className="h-4 w-4" />
                </span>
                <div>
                  <p className="text-sm font-semibold text-slate-950">{point.title}</p>
                  <p className="mt-0.5 text-xs leading-relaxed text-[#6b5f4c]">{point.body}</p>
                </div>
              </div>
            ))}
          </div>
        </div>

        {/* Live workspace */}
        <section className="border-b border-slate-900/5 bg-white">
          <div className="mx-auto max-w-7xl px-5 py-14 lg:px-8 lg:py-16">
            <div className="grid gap-8 lg:grid-cols-[minmax(0,0.72fr)_minmax(0,1.28fr)] lg:items-center lg:gap-12">
              <div>
                <p className="text-[11px] font-semibold uppercase tracking-[0.16em] text-[#0b2b3c]">
                  Live workspace
                </p>
                <h2 className="mt-2 max-w-sm text-2xl font-semibold tracking-[-0.02em] text-slate-950 sm:text-3xl">
                  One record, every step, as it happens.
                </h2>
                <p className="mt-2 max-w-sm text-sm leading-relaxed text-slate-600">
                  The demo company runs this purchase through all six stages. Press play or pick a
                  step.
                </p>
                <a
                  href="#tour"
                  className="mt-4 inline-flex items-center gap-1.5 text-xs font-semibold text-[#0b2b3c] hover:text-[#0e3a50]"
                >
                  Skip to the screens
                  <Icon name="arrow-right" className="h-3.5 w-3.5" />
                </a>
              </div>
              <WorkflowShowcase />
            </div>
          </div>
        </section>

        {/* Problem */}
        <section className="mx-auto max-w-7xl px-5 py-16 lg:px-8 lg:py-24">
          <div className="max-w-2xl">
            <p className="text-[11px] font-semibold uppercase tracking-[0.16em] text-[#0b2b3c]">
              Where procurement breaks
            </p>
            <h2 className="mt-3 text-3xl font-semibold tracking-[-0.02em] text-[#0b2b3c] sm:text-4xl">
              The work is connected. The tools are not.
            </h2>
            <p className="mt-4 text-base leading-relaxed text-slate-600">
              A purchase passes through five people and six systems. Each hand-off loses a little
              context, and the last person to see the invoice has the least information.
            </p>
          </div>

          <div className="mt-10 grid gap-4 md:grid-cols-3">
            {gaps.map((gap, index) => (
              <article
                key={gap.title}
                className="group relative overflow-hidden rounded-2xl border border-slate-200 bg-white p-6 transition hover:border-slate-300 hover:shadow-[0_18px_40px_-30px_rgba(9,45,66,0.5)]"
              >
                <span className="font-mono text-[11px] text-slate-400">0{index + 1}</span>
                <h3 className="mt-2 text-lg font-semibold tracking-tight text-slate-900">{gap.title}</h3>
                <p className="mt-2 text-sm leading-relaxed text-slate-600">{gap.body}</p>
                <p className="mt-4 flex items-start gap-2 border-t border-slate-100 pt-4 text-sm font-medium text-slate-800">
                  <Icon name="arrow-right" className="mt-0.5 h-4 w-4 shrink-0 text-[#0b2b3c]" />
                  {gap.fix}
                </p>
              </article>
            ))}
          </div>
        </section>

        {/* Workflow */}
        <section id="workflow" className="scroll-mt-24 border-y border-slate-900/5 bg-white">
          <div className="mx-auto max-w-7xl px-5 py-16 lg:px-8 lg:py-24">
            <div className="flex flex-wrap items-end justify-between gap-6">
              <div className="max-w-2xl">
                <p className="text-[11px] font-semibold uppercase tracking-[0.16em] text-[#0b2b3c]">
                  One record, six hand-offs
                </p>
                <h2 className="mt-3 text-3xl font-semibold tracking-[-0.02em] text-[#0b2b3c] sm:text-4xl">
                  The whole purchase stays in view.
                </h2>
                <p className="mt-4 text-base leading-relaxed text-slate-600">
                  Pick a step to see who acts, what the system does and the rule that keeps it
                  safe.
                </p>
              </div>
              <p className="max-w-xs text-sm text-slate-500">
                The same record follows the request from draft to payment. No re-typing between
                tools.
              </p>
            </div>

            <div className="mt-10 grid gap-6 lg:grid-cols-[320px_minmax(0,1fr)]">
              <ol className="flex gap-2 overflow-x-auto pb-1 lg:flex-col lg:overflow-visible">
                {workflowSteps.map((step, index) => {
                  const isActive = index === workflowIndex
                  return (
                    <li key={step.label} className="shrink-0 lg:shrink">
                      <button
                        type="button"
                        onClick={() => setWorkflowIndex(index)}
                        aria-current={isActive ? 'step' : undefined}
                        className={`flex w-56 items-center gap-3 rounded-xl border px-3.5 py-3 text-left transition lg:w-full ${
                          isActive
                            ? 'border-[#0b2b3c]/30 bg-[#0b2b3c]/[0.05] shadow-sm'
                            : 'border-slate-200 bg-white hover:border-slate-300'
                        }`}
                      >
                        <span
                          className={`flex h-8 w-8 shrink-0 items-center justify-center rounded-lg ${
                            isActive ? 'bg-[#0b2b3c] text-white' : 'bg-slate-100 text-slate-500'
                          }`}
                        >
                          <Icon name={step.icon} className="h-4 w-4" />
                        </span>
                        <span className="min-w-0">
                          <span className="flex items-baseline gap-1.5">
                            <span className="font-mono text-[10px] text-slate-400">0{index + 1}</span>
                            <span
                              className={`text-sm font-semibold ${isActive ? 'text-[#0b2b3c]' : 'text-slate-800'}`}
                            >
                              {step.label}
                            </span>
                          </span>
                          <span className="mt-0.5 block truncate text-xs text-slate-500">{step.subtitle}</span>
                        </span>
                      </button>
                    </li>
                  )
                })}
              </ol>

              <div className="rounded-2xl border border-slate-200 bg-[#fbfaf8] p-6 sm:p-8">
                <div className="flex flex-wrap items-center justify-between gap-3">
                  <span className="inline-flex items-center gap-2 rounded-full border border-slate-200 bg-white px-3 py-1 text-xs font-medium text-slate-700">
                    <Icon name={activeWorkflow.icon} className="h-3.5 w-3.5 text-[#0b2b3c]" />
                    Step 0{workflowIndex + 1} · {activeWorkflow.label}
                  </span>
                  <span className="text-xs text-slate-500">{activeWorkflow.who}</span>
                </div>

                <h3 className="mt-5 max-w-xl text-2xl font-semibold tracking-tight text-slate-950">
                  {activeWorkflow.subtitle}
                </h3>
                <p className="mt-3 max-w-2xl text-sm leading-relaxed text-slate-600 sm:text-base">
                  {activeWorkflow.body}
                </p>

                <dl className="mt-6 grid gap-3 sm:grid-cols-2">
                  <div className="rounded-xl border border-slate-200 bg-white p-4">
                    <dt className="flex items-center gap-1.5 text-[11px] font-semibold uppercase tracking-wide text-slate-400">
                      <Icon name="layers" className="h-3.5 w-3.5" />
                      What the system does
                    </dt>
                    <dd className="mt-1.5 text-sm leading-relaxed text-slate-700">{activeWorkflow.system}</dd>
                  </div>
                  <div className="rounded-xl border border-slate-200 bg-white p-4">
                    <dt className="flex items-center gap-1.5 text-[11px] font-semibold uppercase tracking-wide text-slate-400">
                      <Icon name="shield" className="h-3.5 w-3.5" />
                      Guardrail
                    </dt>
                    <dd className="mt-1.5 text-sm leading-relaxed text-slate-700">
                      {activeWorkflow.guardrail}
                    </dd>
                  </div>
                </dl>

                <ul className="mt-4 flex flex-wrap gap-1.5">
                  {activeWorkflow.tags.map((tag) => (
                    <li
                      key={tag}
                      className="rounded-full border border-slate-200 bg-white px-2.5 py-1 text-[11px] text-slate-600"
                    >
                      {tag}
                    </li>
                  ))}
                </ul>
              </div>
            </div>
          </div>
        </section>

        {/* Product tour */}
        <section id="tour" className="scroll-mt-24">
          <div className="mx-auto max-w-7xl px-5 py-16 lg:px-8 lg:py-24">
            <div className="flex flex-wrap items-end justify-between gap-6">
              <div className="max-w-2xl">
                <p className="text-[11px] font-semibold uppercase tracking-[0.16em] text-[#0b2b3c]">
                  See it work
                </p>
                <h2 className="mt-3 text-3xl font-semibold tracking-[-0.02em] text-[#0b2b3c] sm:text-4xl">
                  A guided tour of the real screens.
                </h2>
                <p className="mt-4 text-base leading-relaxed text-slate-600">
                  Eight screens from the running demo workspace, in workflow order. Click a step
                  or press play. No account is needed.
                </p>
              </div>
              <span className="inline-flex items-center gap-2 rounded-full border border-emerald-200 bg-emerald-50 px-3 py-1.5 text-xs font-medium text-emerald-800">
                <span className="h-1.5 w-1.5 rounded-full bg-emerald-500" />
                Captured from the live app
              </span>
            </div>

            <div className="mt-10">
              <ProductTour active={tourIndex} onChange={setTourIndex} />
            </div>
          </div>
        </section>

        {/* Features */}
        <section className="border-y border-slate-900/5 bg-white">
          <div className="mx-auto max-w-7xl px-5 py-16 lg:px-8 lg:py-24">
            <div className="max-w-2xl">
              <p className="text-[11px] font-semibold uppercase tracking-[0.16em] text-[#0b2b3c]">
                What is inside
              </p>
              <h2 className="mt-3 text-3xl font-semibold tracking-[-0.02em] text-[#0b2b3c] sm:text-4xl">
                One system for the whole purchase.
              </h2>
              <p className="mt-4 text-base leading-relaxed text-slate-600">
                Each module is useful alone. Together they remove the re-typing between request,
                order, delivery and payment.
              </p>
            </div>

            <div className="mt-10 grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
              {features.map((feature) => (
                <article
                  key={feature.title}
                  className="group rounded-2xl border border-slate-200 bg-[#fbfaf8] p-5 transition hover:-translate-y-0.5 hover:border-[#0b2b3c]/20 hover:bg-white hover:shadow-[0_18px_40px_-32px_rgba(9,45,66,0.5)]"
                >
                  <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-white text-[#0b2b3c] shadow-sm ring-1 ring-slate-200">
                    <Icon name={feature.icon} className="h-4.5 w-4.5" />
                  </span>
                  <h3 className="mt-4 text-sm font-semibold text-slate-900">{feature.title}</h3>
                  <p className="mt-1.5 text-xs leading-relaxed text-slate-600">{feature.body}</p>
                </article>
              ))}
            </div>

            <div className="mt-4 grid gap-3 rounded-2xl border border-slate-200 bg-[#fbfaf8] p-5 sm:grid-cols-3">
              {[
                ['Budget checks', 'Department budgets stop overspend before approval.'],
                ['Delegations', 'An approver can hand over authority with a date range.'],
                ['Audit logs', 'Append-only records of sign-ins and procurement actions.'],
              ].map(([title, body]) => (
                <div key={title} className="flex items-start gap-2.5">
                  <Icon name="lock" className="mt-0.5 h-4 w-4 shrink-0 text-slate-400" />
                  <p className="text-xs leading-relaxed text-slate-600">
                    <span className="font-semibold text-slate-900">{title}. </span>
                    {body}
                  </p>
                </div>
              ))}
            </div>
          </div>
        </section>

        {/* Roles */}
        <section id="roles" className="scroll-mt-24">
          <div className="mx-auto max-w-7xl px-5 py-16 lg:px-8 lg:py-24">
            <div className="flex flex-wrap items-end justify-between gap-6">
              <div className="max-w-2xl">
                <p className="text-[11px] font-semibold uppercase tracking-[0.16em] text-[#0b2b3c]">
                  Built for teams
                </p>
                <h2 className="mt-3 text-3xl font-semibold tracking-[-0.02em] text-[#0b2b3c] sm:text-4xl">
                  Five roles. Five clear views.
                </h2>
                <p className="mt-4 text-base leading-relaxed text-slate-600">
                  Access is part of the product, not an afterthought. Pick a role to see its main
                  screen in the tour.
                </p>
              </div>
            </div>

            <div className="mt-10 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
              {roles.map((role, index) => (
                <article
                  key={role.name}
                  className={`flex flex-col rounded-2xl border border-slate-200 bg-white p-5 ${
                    index === 4 ? 'sm:col-span-2 lg:col-span-1' : ''
                  }`}
                >
                  <span
                    className={`inline-flex w-fit rounded-full border px-2.5 py-1 text-[11px] font-semibold ${role.tint}`}
                  >
                    {role.name}
                  </span>
                  <p className="mt-3 text-sm leading-relaxed text-slate-600">{role.body}</p>
                  <ul className="mt-3 space-y-1.5">
                    {role.points.map((point) => (
                      <li key={point} className="flex items-start gap-2 text-xs text-slate-600">
                        <Icon name="check" className="mt-0.5 h-3.5 w-3.5 shrink-0 text-emerald-600" />
                        {point}
                      </li>
                    ))}
                  </ul>
                  <button
                    type="button"
                    onClick={() => openTour(role.tourIndex)}
                    className="mt-4 inline-flex items-center gap-1.5 self-start text-xs font-semibold text-[#0b2b3c] transition hover:text-[#0e3a50]"
                  >
                    Show this role
                    <Icon name="arrow-right" className="h-3.5 w-3.5" />
                  </button>
                </article>
              ))}
            </div>
          </div>
        </section>

        {/* Assistant */}
        <section id="assistant" className="scroll-mt-24 border-y border-slate-900/5 bg-[#0b2b3c] text-white">
          <div className="mx-auto grid max-w-7xl gap-10 px-5 py-16 lg:grid-cols-2 lg:items-center lg:px-8 lg:py-24">
            <div>
              <p className="text-[11px] font-semibold uppercase tracking-[0.16em] text-[#e9d2a4]">
                AI with permission
              </p>
              <h2 className="mt-3 text-3xl font-semibold tracking-[-0.02em] sm:text-4xl">
                Ask the workspace, not a spreadsheet.
              </h2>
              <p className="mt-4 max-w-lg text-base leading-relaxed text-sky-100/80">
                The assistant reads the records the signed-in user is allowed to see. It answers
                with the approved tools, and it says when it does not know.
              </p>
              <ul className="mt-6 space-y-3 text-sm text-sky-100/90">
                {[
                  'Answers scope to role: a requester never sees finance records.',
                  'Totals come from the database, not from the model.',
                  'Invoice extraction falls back to manual review without a provider key.',
                ].map((item) => (
                  <li key={item} className="flex items-start gap-2.5">
                    <Icon name="shield" className="mt-0.5 h-4 w-4 shrink-0 text-sky-300" />
                    {item}
                  </li>
                ))}
              </ul>
            </div>

            <div className="rounded-2xl border border-white/10 bg-white/[0.06] p-4 backdrop-blur">
              <div className="flex items-center justify-between gap-3 border-b border-white/10 pb-3">
                <div className="flex items-center gap-2">
                  <span className="flex h-7 w-7 items-center justify-center rounded-full bg-sky-400/20 text-sky-200">
                    <Icon name="sparkles" className="h-3.5 w-3.5" />
                  </span>
                  <p className="text-sm font-medium">ProcureMind assistant</p>
                </div>
                <span className="rounded-full bg-white/10 px-2 py-0.5 text-[10px] uppercase tracking-wide text-sky-200">
                  Role scoped
                </span>
              </div>

              <div className="mt-3 flex flex-wrap gap-1.5">
                {assistantQuestions.map((item, index) => (
                  <button
                    key={item.question}
                    type="button"
                    onClick={() => setAssistantIndex(index)}
                    className={`rounded-full border px-2.5 py-1.5 text-[11px] transition ${
                      index === assistantIndex
                        ? 'border-sky-300/70 bg-sky-400/20 text-white'
                        : 'border-white/15 text-sky-100/80 hover:border-white/30'
                    }`}
                  >
                    {item.question}
                  </button>
                ))}
              </div>

              <div className="mt-4 space-y-3">
                <div className="ml-auto max-w-[85%] rounded-2xl rounded-br-sm bg-sky-400/15 px-3.5 py-2.5 text-sm text-sky-50">
                  {activeAnswer.question}
                </div>
                <div className="max-w-[92%] rounded-2xl rounded-bl-sm bg-white px-3.5 py-3 text-sm leading-relaxed text-slate-700">
                  {activeAnswer.answer}
                </div>
              </div>

              <div className="mt-3 flex flex-wrap gap-1.5">
                {activeAnswer.chips.map((chip) => (
                  <span
                    key={chip}
                    className="rounded-md border border-slate-200 bg-slate-50 px-2 py-1 text-[10px] font-medium text-slate-600"
                  >
                    {chip}
                  </span>
                ))}
              </div>
            </div>
          </div>
        </section>

        {/* Access / demo */}
        <section className="mx-auto max-w-7xl px-5 py-16 lg:px-8 lg:py-24">
          <div className="grid gap-8 lg:grid-cols-[1fr_0.95fr] lg:gap-12">
            <div>
              <p className="text-[11px] font-semibold uppercase tracking-[0.16em] text-[#0b2b3c]">
                Trying it
              </p>
              <h2 className="mt-3 text-3xl font-semibold tracking-[-0.02em] text-[#0b2b3c] sm:text-4xl">
                A tour first. A demo second. No empty sign-up.
              </h2>
              <p className="mt-4 max-w-xl text-base leading-relaxed text-slate-600">
                ProcureMind is installed for one company. Accounts are created by an
                administrator, with a department and a role. That is why there is no public
                &ldquo;start free&rdquo; button — and why the demo already has a full story to show.
              </p>

              <div className="mt-7 rounded-2xl border border-amber-200 bg-amber-50 p-5">
                <p className="flex items-start gap-2 text-sm leading-relaxed text-amber-950">
                  <Icon name="bolt" className="mt-0.5 h-4 w-4 shrink-0 text-amber-600" />
                  <span>
                    <span className="font-semibold">For reviewers:</span> sign in to the shared demo
                    company with the demo details you were given. One account per role. Switch
                    accounts to see the requester, manager, procurement and finance views.
                  </span>
                </p>
              </div>
            </div>

            <ol className="space-y-3">
              {[
                {
                  title: 'Tour the product, no account',
                  body: 'The eight screens above are the fastest way to understand the flow. They come from the running app.',
                  action: { label: 'Open the tour', href: '#tour' },
                },
                {
                  title: 'Enter the shared demo company',
                  body: 'The demo company is one fictional organisation with requests, orders, receipts and invoices already in place. Demo sign-in details are shared with reviewers.',
                  action: { label: 'Enter the demo', href: '/login?demo=1' },
                },
                {
                  title: 'Use it with a real team',
                  body: 'An administrator creates accounts, assigns departments and roles, and sets the approval rules. Every action is then written to the audit log.',
                  action: null,
                },
              ].map((item, index) => (
                <li
                  key={item.title}
                  className="flex gap-4 rounded-2xl border border-slate-200 bg-white p-5"
                >
                  <span className="flex h-8 w-8 shrink-0 items-center justify-center rounded-full bg-slate-900 font-mono text-xs font-semibold text-white">
                    {index + 1}
                  </span>
                  <div>
                    <h3 className="text-sm font-semibold text-slate-900">{item.title}</h3>
                    <p className="mt-1 text-sm leading-relaxed text-slate-600">{item.body}</p>
                    {item.action ? (
                      item.action.href.startsWith('#') ? (
                        <a
                          href={item.action.href}
                          className="mt-2.5 inline-flex items-center gap-1.5 text-xs font-semibold text-[#0b2b3c] hover:text-[#0e3a50]"
                        >
                          {item.action.label}
                          <Icon name="arrow-right" className="h-3.5 w-3.5" />
                        </a>
                      ) : (
                        <Link
                          to={item.action.href}
                          className="mt-2.5 inline-flex items-center gap-1.5 text-xs font-semibold text-[#0b2b3c] hover:text-[#0e3a50]"
                        >
                          {item.action.label}
                          <Icon name="arrow-right" className="h-3.5 w-3.5" />
                        </Link>
                      )
                    ) : null}
                  </div>
                </li>
              ))}
            </ol>
          </div>
        </section>

        {/* FAQ */}
        <section className="border-t border-slate-900/5 bg-white">
          <div className="mx-auto max-w-4xl px-5 py-16 lg:px-8 lg:py-24">
            <h2 className="text-3xl font-semibold tracking-[-0.02em] text-[#0b2b3c] sm:text-4xl">
              Questions, answered.
            </h2>
            <div className="mt-8 divide-y divide-slate-200 border-y border-slate-200">
              {faqs.map((faq) => (
                <details key={faq.question} className="group py-4">
                  <summary className="flex cursor-pointer list-none items-center justify-between gap-4 text-sm font-medium text-slate-900 marker:hidden">
                    {faq.question}
                    <span className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full border border-slate-300 text-slate-500 transition group-open:rotate-45">
                      <svg viewBox="0 0 24 24" className="h-3.5 w-3.5" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                        <path d="M12 5v14M5 12h14" strokeLinecap="round" />
                      </svg>
                    </span>
                  </summary>
                  <p className="mt-2 max-w-3xl pr-10 text-sm leading-relaxed text-slate-600">{faq.answer}</p>
                </details>
              ))}
            </div>
          </div>
        </section>

        {/* Final CTA */}
        <section className="mx-auto max-w-7xl px-5 pb-16 lg:px-8 lg:pb-24">
          <div className="relative overflow-hidden rounded-3xl bg-[#0b2b3c] px-6 py-12 text-white sm:px-12">
            <div
              aria-hidden="true"
              className="pointer-events-none absolute -right-20 -top-24 h-72 w-72 rounded-full bg-[#f1d29a]/15 blur-3xl"
            />
            <div
              aria-hidden="true"
              className="pointer-events-none absolute -bottom-32 left-1/3 h-72 w-72 rounded-full bg-emerald-300/10 blur-3xl"
            />
            <div className="relative flex flex-wrap items-end justify-between gap-8">
              <div className="max-w-2xl">
                <p className="text-[11px] font-semibold uppercase tracking-[0.16em] text-[#e9d2a4]">
                  From request to payment
                </p>
                <h2 className="mt-3 text-3xl font-semibold tracking-[-0.02em] sm:text-4xl">
                  See the whole workflow in sixty seconds.
                </h2>
                <p className="mt-3 text-sm leading-relaxed text-sky-100/80 sm:text-base">
                  Eight real screens, six hand-offs and the rule behind each one. No sign-up, no
                  sales call.
                </p>
              </div>
              <div className="flex flex-wrap gap-2.5">
                <a
                  href="#tour"
                  className="inline-flex items-center gap-2 rounded-full bg-white px-5 py-3 text-sm font-semibold text-[#0b2b3c] transition hover:bg-[#f8f5ee]"
                >
                  <Icon name="play" className="h-3.5 w-3.5" />
                  Take the tour
                </a>
                <Link
                  to={isAuthenticated ? '/app' : '/login'}
                  className="inline-flex items-center gap-2 rounded-full border border-white/25 px-5 py-3 text-sm font-semibold text-white transition hover:bg-white/10"
                >
                  {isAuthenticated ? 'Open workspace' : 'Sign in'}
                  <Icon name="arrow-right" className="h-3.5 w-3.5" />
                </Link>
              </div>
            </div>
          </div>
        </section>
      </main>

      <footer className="border-t border-slate-900/5 bg-[#f8f5ee]">
        <div className="mx-auto grid max-w-7xl gap-8 px-5 py-12 sm:grid-cols-2 lg:grid-cols-4 lg:px-8">
          <div>
            <a href="#top" className="flex items-center gap-2.5">
              <BrandMark className="h-8 w-8" />
              <span className="text-sm font-semibold tracking-tight text-slate-900">ProcureMind AI</span>
            </a>
            <p className="mt-3 max-w-xs text-xs leading-relaxed text-slate-500">
              Procurement and vendor intelligence for teams that need a clear trail from request
              to payment.
            </p>
          </div>
          <div>
            <p className="text-[11px] font-semibold uppercase tracking-[0.14em] text-slate-400">Product</p>
            <ul className="mt-3 space-y-2 text-xs text-slate-600">
              <li><a className="hover:text-slate-950" href="#workflow">Workflow</a></li>
              <li><a className="hover:text-slate-950" href="#tour">Product tour</a></li>
              <li><a className="hover:text-slate-950" href="#roles">Roles</a></li>
              <li><a className="hover:text-slate-950" href="#assistant">AI assistant</a></li>
            </ul>
          </div>
          <div>
            <p className="text-[11px] font-semibold uppercase tracking-[0.14em] text-slate-400">Access</p>
            <ul className="mt-3 space-y-2 text-xs text-slate-600">
              <li><Link className="hover:text-slate-950" to="/login">Sign in</Link></li>
              <li><Link className="hover:text-slate-950" to="/forgot-password">Reset password</Link></li>
              <li><a className="hover:text-slate-950" href="#tour">Demo tour</a></li>
            </ul>
          </div>
          <div>
            <p className="text-[11px] font-semibold uppercase tracking-[0.14em] text-slate-400">The build</p>
            <p className="mt-3 text-xs leading-relaxed text-slate-500">
              React and TypeScript in the browser. ASP.NET Core and SQL Server behind it. Role-based
              access, audit logging and deterministic money rules.
            </p>
          </div>
        </div>
        <div className="border-t border-slate-900/5">
          <div className="mx-auto flex max-w-7xl flex-wrap items-center justify-between gap-2 px-5 py-5 text-[11px] text-slate-400 lg:px-8">
            <p>© {new Date().getFullYear()} ProcureMind AI. Demo data is fictional.</p>
            <p>Built for procurement teams that need one source of truth.</p>
          </div>
        </div>
      </footer>
    </div>
  )
}
