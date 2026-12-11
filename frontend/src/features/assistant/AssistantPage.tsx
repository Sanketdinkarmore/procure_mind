import { useEffect, useRef, useState } from 'react'
import { useMutation } from '@tanstack/react-query'
import { ApiError } from '../../lib/api'
import { askAssistant, type AssistantResponse } from './assistantApi'

type Turn = {
  id: number
  question: string
  response?: AssistantResponse
  error?: string
}

const suggestions = [
  'What is our spending over the last 12 months?',
  'Which vendor do we spend the most with?',
  'Are there any invoice discrepancies?',
  'How many requests are waiting for approval?',
  'What is the status of our invoices?',
  'What is the status of our purchase orders?',
]

const toolLabels: Record<string, string> = {
  spending_summary: 'Spending',
  vendor_performance: 'Vendors',
  discrepancy_summary: 'Discrepancies',
  pending_approvals: 'Approvals',
  invoice_status: 'Invoices',
  purchase_order_status: 'Purchase orders',
}

const numberFormat = new Intl.NumberFormat('en-IN', { maximumFractionDigits: 2 })

function humanize(key: string) {
  const spaced = key
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .replace(/_/g, ' ')
    .toLowerCase()
  return spaced.charAt(0).toUpperCase() + spaced.slice(1)
}

/** Turns the tool payload into readable figures; anything odd is left out. */
function facts(data: unknown) {
  if (!data || typeof data !== 'object' || Array.isArray(data)) return []
  return Object.entries(data as Record<string, unknown>)
    .filter(([key, value]) => key !== 'scoped' && key !== 'scopedNote' && value !== null)
    .map(([key, value]) => ({
      label: humanize(key),
      value:
        typeof value === 'number'
          ? numberFormat.format(value)
          : typeof value === 'boolean'
            ? value
              ? 'Yes'
              : 'No'
            : String(value),
    }))
}

export function AssistantPage() {
  const [question, setQuestion] = useState('')
  const [turns, setTurns] = useState<Turn[]>([])
  const nextId = useRef(1)
  const endRef = useRef<HTMLDivElement | null>(null)

  const mutation = useMutation({
    mutationFn: (asked: string) => askAssistant(asked),
  })

  useEffect(() => {
    endRef.current?.scrollIntoView({ behavior: 'smooth', block: 'nearest' })
  }, [turns])

  function ask(text: string) {
    const asked = text.trim()
    if (!asked || mutation.isPending) return

    const id = nextId.current++
    setTurns((current) => [...current, { id, question: asked }])
    setQuestion('')

    mutation.mutate(asked, {
      onSuccess: (response) => {
        setTurns((current) =>
          current.map((turn) => (turn.id === id ? { ...turn, response } : turn)),
        )
      },
      onError: (error) => {
        setTurns((current) =>
          current.map((turn) =>
            turn.id === id
              ? {
                  ...turn,
                  error:
                    error instanceof ApiError && error.status === 401
                      ? 'Your session expired. Sign in again to ask questions.'
                      : error instanceof ApiError
                        ? error.message
                        : 'Could not answer the question. Try again.',
                }
              : turn,
          ),
        )
      },
    })
  }

  const scoped = turns.some(
    (turn) =>
      turn.response?.data &&
      typeof turn.response.data === 'object' &&
      (turn.response.data as { scoped?: boolean }).scoped === true,
  )

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-semibold text-slate-900">Procurement assistant</h1>
        <p className="mt-1 text-sm text-slate-600">
          Ask about spending, vendors, discrepancies, approvals, invoices and purchase orders. Every
          answer is read from your own procurement data, scoped to what your role can see.
        </p>
      </div>

      <div className="rounded-2xl border border-slate-200 bg-white/80">
        <div className="min-h-[18rem] space-y-4 p-5">
          {turns.length === 0 ? (
            <div className="space-y-4">
              <div>
                <p className="text-sm font-medium text-slate-800">Try one of these</p>
                <p className="mt-1 text-sm text-slate-500">
                  The assistant answers from live records — no setup needed.
                </p>
              </div>
              <div className="flex flex-wrap gap-2">
                {suggestions.map((suggestion) => (
                  <button
                    key={suggestion}
                    type="button"
                    onClick={() => ask(suggestion)}
                    disabled={mutation.isPending}
                    className="rounded-full border border-slate-200 bg-white px-3 py-1.5 text-left text-sm text-slate-700 transition hover:border-sky-300 hover:bg-sky-50 hover:text-sky-900 disabled:opacity-50"
                  >
                    {suggestion}
                  </button>
                ))}
              </div>
            </div>
          ) : null}

          {turns.map((turn) => {
            const factsList = turn.response ? facts(turn.response.data) : []

            return (
              <div key={turn.id} className="space-y-3">
                <div className="flex justify-end">
                  <p className="max-w-[85%] rounded-2xl rounded-br-sm bg-sky-700 px-4 py-2 text-sm text-white">
                    {turn.question}
                  </p>
                </div>

                {!turn.response && !turn.error ? (
                  <div className="flex items-center gap-2 text-sm text-slate-500">
                    <span className="h-3 w-3 animate-pulse rounded-full bg-sky-600" />
                    Reading your procurement data…
                  </div>
                ) : null}

                {turn.error ? (
                  <div className="rounded-2xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800">
                    {turn.error}
                  </div>
                ) : null}

                {turn.response ? (
                  <div className="rounded-2xl border border-slate-200 bg-white p-4">
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="rounded-full bg-sky-100 px-2.5 py-0.5 text-xs font-medium text-sky-900">
                        {toolLabels[turn.response.tool] ?? humanize(turn.response.tool)}
                      </span>
                      {(turn.response.data as { scoped?: boolean } | null)?.scoped ? (
                        <span className="rounded-full bg-slate-100 px-2.5 py-0.5 text-xs text-slate-600">
                          Limited to your records
                        </span>
                      ) : null}
                    </div>

                    <p className="mt-3 text-sm leading-relaxed text-slate-800">
                      {turn.response.answer}
                    </p>

                    {factsList.length > 0 ? (
                      <dl className="mt-4 grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
                        {factsList.map((fact) => (
                          <div key={fact.label} className="rounded-xl bg-slate-50 px-3 py-2">
                            <dt className="text-xs text-slate-500">{fact.label}</dt>
                            <dd className="text-sm font-medium tabular-nums text-slate-900">
                              {fact.value}
                            </dd>
                          </div>
                        ))}
                      </dl>
                    ) : null}
                  </div>
                ) : null}
              </div>
            )
          })}

          <div ref={endRef} />
        </div>

        <form
          onSubmit={(event) => {
            event.preventDefault()
            ask(question)
          }}
          className="flex flex-wrap gap-2 border-t border-slate-200 p-4"
        >
          <input
            value={question}
            onChange={(event) => setQuestion(event.target.value)}
            placeholder="e.g. Are there any invoice discrepancies?"
            aria-label="Ask the procurement assistant"
            className="min-w-0 flex-1 rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-sky-500 focus:outline-none focus:ring-2 focus:ring-sky-500/30"
          />
          <button
            type="submit"
            disabled={mutation.isPending || !question.trim()}
            className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-50"
          >
            {mutation.isPending ? 'Thinking…' : 'Ask'}
          </button>
          {turns.length > 0 ? (
            <button
              type="button"
              onClick={() => setTurns([])}
              className="rounded-lg border border-slate-300 px-3 py-2 text-sm text-slate-600 hover:bg-slate-50"
            >
              Clear
            </button>
          ) : null}
        </form>
      </div>

      <p className="text-xs text-slate-500">
        The assistant summarises records you are already allowed to view; it never widens your access.
        {scoped ? ' Answers shown are limited to the requests, orders and invoices you can reach.' : ''}
      </p>
    </div>
  )
}
