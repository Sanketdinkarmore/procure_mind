import { useState, type FormEvent } from 'react'
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { PasswordInput } from '../../components/PasswordInput'
import { useAuth } from './AuthContext'

// Build-time value from the server .env (DEMO_DATA_PASSWORD, passed as a Docker build
// arg). Empty means no prefill, so no password is shipped in the bundle.
const DEMO_PASSWORD = (import.meta.env.VITE_DEMO_PASSWORD as string | undefined) ?? ''

export function LoginPage() {
  const { login, isAuthenticated } = useAuth()
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  // Demo account for the public site. The landing page links here with ?demo=1 and fills
  // both fields; a plain /login keeps the password empty. The default administrator is
  // never shown. Set DemoData__Password when seeding the demo data.
  const demoRequested = searchParams.get('demo') === '1' && DEMO_PASSWORD.length > 0
  const [email, setEmail] = useState('demo.admin@procuremind.local')
  const [password, setPassword] = useState(demoRequested ? DEMO_PASSWORD : '')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  if (isAuthenticated) {
    return <Navigate to="/app" replace />
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault()
    setSubmitting(true)
    setError(null)

    try {
      await login({ email, password })
      navigate('/app', { replace: true })
    } catch (err) {
      const message = err instanceof ApiError ? err.message : 'Login failed.'
      setError(message)
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <main className="mx-auto flex min-h-[70vh] max-w-md flex-col justify-center px-6 py-16">
      <h1 className="text-3xl font-semibold text-slate-900">Sign in</h1>
      <p className="mt-2 text-slate-600">
        Sign in with your ProcureMind account.
      </p>

      <form onSubmit={onSubmit} className="mt-8 space-y-4 rounded-2xl border border-slate-200 bg-white/90 p-6 shadow-sm">
        <label className="block text-sm font-medium text-slate-700">
          Email
          <input placeholder="you@company.com"
            className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2"
            type="email"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            required
          />
        </label>

        <label className="block text-sm font-medium text-slate-700">
          Password
          <PasswordInput
            className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            autoComplete="current-password"
            required
          />
        </label>

        {error ? <p className="text-sm text-red-600">{error}</p> : null}

        <button
          type="submit"
          disabled={submitting}
          className="w-full rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-60"
        >
          {submitting ? 'Signing in…' : 'Sign in'}
        </button>

        <Link to="/forgot-password" className="block text-center text-sm text-sky-700 hover:underline">
          Forgot your password?
        </Link>
      </form>
    </main>
  )
}
