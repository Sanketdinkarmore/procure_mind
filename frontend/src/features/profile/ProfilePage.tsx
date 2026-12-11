import { useEffect, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '../../lib/api'
import { ErrorState, LoadingBlock } from '../../components/Feedback'
import { PasswordInput } from '../../components/PasswordInput'
import { useAuth } from '../auth/AuthContext'
import { changeMyPassword, getMyProfile, updateMyProfile } from './profileApi'

const inputClass =
  'mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 focus:border-sky-500 focus:outline-none focus:ring-2 focus:ring-sky-500/30'

export function ProfilePage() {
  const { refreshProfile } = useAuth()
  const queryClient = useQueryClient()

  const profileQuery = useQuery({ queryKey: ['my-profile'], queryFn: getMyProfile })

  const [firstName, setFirstName] = useState('')
  const [lastName, setLastName] = useState('')
  const [approvalEmails, setApprovalEmails] = useState(true)
  const [overdueEmails, setOverdueEmails] = useState(true)
  const [dailyDigest, setDailyDigest] = useState(true)
  const [detailNotice, setDetailNotice] = useState<string | null>(null)
  const [detailError, setDetailError] = useState<string | null>(null)

  const [currentPassword, setCurrentPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const [passwordNotice, setPasswordNotice] = useState<string | null>(null)
  const [passwordError, setPasswordError] = useState<string | null>(null)

  useEffect(() => {
    const profile = profileQuery.data
    if (!profile) return
    setFirstName(profile.firstName)
    setLastName(profile.lastName)
    setApprovalEmails(profile.notifyApprovalEmails)
    setOverdueEmails(profile.notifyOverdueEmails)
    setDailyDigest(profile.notifyDailyDigest)
  }, [profileQuery.data])

  const saveDetails = useMutation({
    mutationFn: updateMyProfile,
    onSuccess: () => {
      setDetailNotice('Profile saved.')
      setDetailError(null)
      void queryClient.invalidateQueries({ queryKey: ['my-profile'] })
      void refreshProfile()
    },
    onError: (error) =>
      setDetailError(error instanceof ApiError ? error.message : 'Could not save your profile.'),
  })

  const savePassword = useMutation({
    mutationFn: () => changeMyPassword(currentPassword, newPassword),
    onSuccess: () => {
      setPasswordNotice('Password changed. Use the new password next time you sign in.')
      setPasswordError(null)
      setCurrentPassword('')
      setNewPassword('')
      setConfirmPassword('')
    },
    onError: (error) =>
      setPasswordError(error instanceof ApiError ? error.message : 'Could not change the password.'),
  })

  function onSaveDetails(event: FormEvent) {
    event.preventDefault()
    setDetailNotice(null)
    setDetailError(null)

    if (!firstName.trim() || !lastName.trim()) {
      setDetailError('First name and last name are required.')
      return
    }

    saveDetails.mutate({
      firstName: firstName.trim(),
      lastName: lastName.trim(),
      notifyApprovalEmails: approvalEmails,
      notifyOverdueEmails: overdueEmails,
      notifyDailyDigest: dailyDigest,
    })
  }

  function onChangePassword(event: FormEvent) {
    event.preventDefault()
    setPasswordNotice(null)
    setPasswordError(null)

    if (newPassword.length < 8) {
      setPasswordError('The new password must be at least 8 characters.')
      return
    }

    if (newPassword !== confirmPassword) {
      setPasswordError('The new password and confirmation do not match.')
      return
    }

    savePassword.mutate()
  }

  if (profileQuery.isPending) {
    return <LoadingBlock label="Loading your profile…" />
  }

  if (profileQuery.isError) {
    return (
      <ErrorState
        message={
          profileQuery.error instanceof ApiError
            ? profileQuery.error.message
            : 'Could not load your profile.'
        }
      />
    )
  }

  const profile = profileQuery.data

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-semibold text-slate-900">My profile</h1>
        <p className="mt-1 text-sm text-slate-600">
          {profile.email} · {profile.roles.join(', ')}
          {profile.departmentName ? ` · ${profile.departmentName}` : ''}
        </p>
      </div>

      <form onSubmit={onSaveDetails} className="rounded-2xl border border-slate-200 bg-white/80 p-6">
        <h2 className="text-lg font-medium text-slate-900">Details and email preferences</h2>

        <div className="mt-4 grid gap-4 md:grid-cols-2">
          <label className="block text-sm font-medium text-slate-700">
            First name
            <input
              className={inputClass}
              value={firstName}
              onChange={(event) => setFirstName(event.target.value)}
              placeholder="Dana"
            />
          </label>
          <label className="block text-sm font-medium text-slate-700">
            Last name
            <input
              className={inputClass}
              value={lastName}
              onChange={(event) => setLastName(event.target.value)}
              placeholder="Reed"
            />
          </label>
        </div>

        <div className="mt-5 space-y-3 rounded-xl bg-slate-50 p-4 text-sm text-slate-700">
          <p className="font-medium text-slate-900">Email me about</p>
          <label className="flex items-center gap-2">
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-slate-300"
              checked={approvalEmails}
              onChange={(event) => setApprovalEmails(event.target.checked)}
            />
            Approvals waiting on me and approval decisions
          </label>
          <label className="flex items-center gap-2">
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-slate-300"
              checked={overdueEmails}
              onChange={(event) => setOverdueEmails(event.target.checked)}
            />
            Overdue invoices
          </label>
          <label className="flex items-center gap-2">
            <input
              type="checkbox"
              className="h-4 w-4 rounded border-slate-300"
              checked={dailyDigest}
              onChange={(event) => setDailyDigest(event.target.checked)}
            />
            One daily digest of what needs my attention
          </label>
          <p className="text-xs text-slate-500">
            In-app notifications are always recorded; these switches only control email.
          </p>
        </div>

        {detailNotice ? (
          <div role="status" className="mt-4 rounded-xl border border-emerald-200 bg-emerald-50 p-3 text-sm text-emerald-800">
            {detailNotice}
          </div>
        ) : null}
        {detailError ? (
          <div className="mt-4" role="alert">
            <ErrorState message={detailError} />
          </div>
        ) : null}

        <button
          type="submit"
          disabled={saveDetails.isPending}
          className="mt-5 rounded-lg bg-sky-700 px-4 py-2 text-sm font-medium text-white hover:bg-sky-800 disabled:opacity-60"
        >
          {saveDetails.isPending ? 'Saving…' : 'Save profile'}
        </button>
      </form>

      <form onSubmit={onChangePassword} className="rounded-2xl border border-slate-200 bg-white/80 p-6">
        <h2 className="text-lg font-medium text-slate-900">Change password</h2>
        <p className="mt-1 text-sm text-slate-600">
          Choose a password you do not use elsewhere. You stay signed in on this device.
        </p>

        <div className="mt-4 grid gap-4 md:grid-cols-3">
          <label className="block text-sm font-medium text-slate-700">
            Current password
            <PasswordInput
              className={inputClass}
              value={currentPassword}
              onChange={(event) => setCurrentPassword(event.target.value)}
              placeholder="Your current password"
              autoComplete="current-password"
            />
          </label>
          <label className="block text-sm font-medium text-slate-700">
            New password
            <PasswordInput
              className={inputClass}
              value={newPassword}
              onChange={(event) => setNewPassword(event.target.value)}
              placeholder="At least 8 characters"
              autoComplete="new-password"
            />
          </label>
          <label className="block text-sm font-medium text-slate-700">
            Confirm new password
            <PasswordInput
              className={inputClass}
              value={confirmPassword}
              onChange={(event) => setConfirmPassword(event.target.value)}
              placeholder="Repeat the new password"
              autoComplete="new-password"
            />
          </label>
        </div>

        {passwordNotice ? (
          <div role="status" className="mt-4 rounded-xl border border-emerald-200 bg-emerald-50 p-3 text-sm text-emerald-800">
            {passwordNotice}
          </div>
        ) : null}
        {passwordError ? (
          <div className="mt-4" role="alert">
            <ErrorState message={passwordError} />
          </div>
        ) : null}

        <button
          type="submit"
          disabled={savePassword.isPending}
          className="mt-5 rounded-lg bg-slate-900 px-4 py-2 text-sm font-medium text-white hover:bg-slate-800 disabled:opacity-60"
        >
          {savePassword.isPending ? 'Changing…' : 'Change password'}
        </button>
      </form>
    </div>
  )
}
