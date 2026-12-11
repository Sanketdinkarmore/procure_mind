import { useApiHealth } from '../../hooks/useApiHealth'

export function FoundationPage() {
  const { health, message } = useApiHealth()

  const badgeClass =
    health === 'healthy'
      ? 'bg-emerald-100 text-emerald-800'
      : health === 'checking'
        ? 'bg-slate-100 text-slate-700'
        : 'bg-amber-100 text-amber-900'

  return (
    <main className="mx-auto flex max-w-5xl flex-col px-6 py-16">
      <h1 className="text-5xl font-semibold tracking-tight text-slate-900">
        ProcureMind AI
      </h1>
      <p className="mt-4 max-w-2xl text-lg text-slate-600">
        Procurement & Vendor Intelligence Platform. This page confirms the React
        frontend can reach the ASP.NET Core API health endpoint.
      </p>

      <section className="mt-10 rounded-2xl border border-slate-200 bg-white/80 p-6 shadow-sm backdrop-blur">
        <div className="flex items-center justify-between gap-4">
          <h2 className="text-lg font-medium text-slate-900">System status</h2>
          <span className={`rounded-full px-3 py-1 text-sm font-medium ${badgeClass}`}>
            {health}
          </span>
        </div>
        <p className="mt-3 text-slate-600">{message}</p>
        <div className="mt-6 flex flex-wrap gap-3">
          <a
            className="rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800"
            href="http://localhost:5080/swagger"
            target="_blank"
            rel="noreferrer"
          >
            Open Swagger
          </a>
          <a
            className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
            href="http://localhost:5080/health"
            target="_blank"
            rel="noreferrer"
          >
            API Health
          </a>
        </div>
      </section>
    </main>
  )
}
