import { useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { ApiError } from '../../lib/api'
import { PasswordInput } from '../../components/PasswordInput'
import { resetPassword } from './authApi'

export function ResetPasswordPage() {
  const [searchParams] = useSearchParams()
  const [email, setEmail] = useState(searchParams.get('email') ?? '')
  const [token, setToken] = useState(searchParams.get('token') ?? '')
  const [newPassword, setNewPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  const [completed, setCompleted] = useState(false)

  async function onSubmit(event: FormEvent) {
    event.preventDefault()
    setError(null)

    if (newPassword !== confirmPassword) {
      setError('The two passwords do not match.')
      return
    }

    setSubmitting(true)

    try {
      await resetPassword(email, token, newPassword)
      setCompleted(true)
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Could not reset the password.')
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <main className="mx-auto flex min-h-[70vh] max-w-md flex-col justify-center px-6 py-16">
      <h1 className="text-3xl font-semibold text-slate-900">Choose a new password</h1>
      <p className="mt-2 text-slate-600">
        Your previous sessions are revoked once the password changes.
      </p>

      {completed ? (
        <div className="mt-8 rounded-2xl border border-emerald-200 bg-emerald-50 p-6">
          <p className="text-sm text-emerald-900">Your password was updated.</p>
          <Link to="/login" className="mt-4 inline-block text-sm text-sky-700 hover:underline">
            Sign in with the new password
          </Link>
        </div>
      ) : (
        <form
          onSubmit={onSubmit}
          className="mt-8 space-y-4 rounded-2xl border border-slate-200 bg-white/90 p-6 shadow-sm"
        >
          <label className="block text-sm font-medium text-slate-700">
            Email
            <input placeholder="you@company.com"
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2"
              type="email"
              value={email}
              onChange={(event) => setEmail(event.target.value)}
              required
            />
          </label>

          <label className="block text-sm font-medium text-slate-700">
            Reset token
            <input placeholder="Paste the token from the reset email"
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 font-mono text-xs"
              value={token}
              onChange={(event) => setToken(event.target.value)}
              required
            />
          </label>

          <label className="block text-sm font-medium text-slate-700">
            New password
            <PasswordInput
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2"
              value={newPassword}
              onChange={(event) => setNewPassword(event.target.value)}
              autoComplete="new-password"
              minLength={8}
              required
            />
          </label>

          <label className="block text-sm font-medium text-slate-700">
            Confirm new password
            <PasswordInput
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2"
              value={confirmPassword}
              onChange={(event) => setConfirmPassword(event.target.value)}
              autoComplete="new-password"
              minLength={8}
              required
            />
          </label>

          {error ? <p className="text-sm text-red-600">{error}</p> : null}

          <button
            type="submit"
            disabled={submitting}
            className="w-full rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-60"
          >
            {submitting ? 'Saving…' : 'Set new password'}
          </button>
        </form>
      )}
    </main>
  )
}
