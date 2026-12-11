import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '../../lib/api'
import { formatDate } from '../../lib/format'
import { useAuth } from '../auth/AuthContext'
import { EmptyState, ErrorState, LoadingBlock } from '../../components/Feedback'
import { StatusBadge } from '../../components/StatusBadge'
import { getEmailMode, listNotifications, listOutbox, markAllNotificationsRead, markNotificationRead } from './notificationsApi'

export function NotificationsPage() {
  const queryClient = useQueryClient()
  const { user, accessToken } = useAuth()
  const isAdmin = user?.roles.includes('Admin') ?? false

  const notificationsQuery = useQuery({
    queryKey: ['notifications', { unreadOnly: false }],
    queryFn: () => listNotifications(false, 1, 50),
    enabled: Boolean(accessToken),
  })

  const outboxQuery = useQuery({
    queryKey: ['outbox'],
    queryFn: () => listOutbox(1, 50),
    enabled: isAdmin,
  })

  const modeQuery = useQuery({
    queryKey: ['email-mode'],
    queryFn: () => getEmailMode(),
    enabled: Boolean(accessToken),
  })

  const markReadMutation = useMutation({
    mutationFn: (id: string) => markNotificationRead(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['notifications'] })
    },
  })

  const markAllMutation = useMutation({
    mutationFn: () => markAllNotificationsRead(),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['notifications'] })
    },
  })

  const unreadCount = notificationsQuery.data?.items.filter((item) => !item.isRead).length ?? 0

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-3xl font-semibold text-slate-900">Notifications</h1>
          <p className="mt-1 text-sm text-slate-600">
            In-app notifications and email delivery status.
          </p>
        </div>
        <div className="flex items-center gap-3">
          {modeQuery.data ? (
            <span className="rounded-full bg-slate-100 px-3 py-1 text-xs font-medium text-slate-700">
              Email mode: {modeQuery.data.mode}
              {modeQuery.data.mode === 'DEMO' ? ' (simulated)' : ''}
            </span>
          ) : null}
          {unreadCount > 0 ? (
            <button
              type="button"
              onClick={() => markAllMutation.mutate()}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
            >
              Mark all read
            </button>
          ) : null}
        </div>
      </div>

      {notificationsQuery.isPending ? <LoadingBlock label="Loading notifications…" /> : null}

      {notificationsQuery.isError ? (
        <ErrorState
          message={
            notificationsQuery.error instanceof ApiError
              ? notificationsQuery.error.message
              : 'Could not load notifications.'
          }
        />
      ) : null}

      {notificationsQuery.data && notificationsQuery.data.items.length === 0 ? (
        <EmptyState title="No notifications" description="You are all caught up." />
      ) : null}

      {isAdmin ? (
        <div className="space-y-4">
          <div className="flex items-center justify-between">
            <h2 className="text-xl font-semibold text-slate-900">Email outbox (admin)</h2>
            <span className="text-xs text-slate-500">Delivery attempts and failures</span>
          </div>

          {outboxQuery.isPending ? <LoadingBlock label="Loading outbox…" /> : null}

          {outboxQuery.isError ? (
            <ErrorState
              message={
                outboxQuery.error instanceof ApiError
                  ? outboxQuery.error.message
                  : 'Could not load outbox.'
              }
            />
          ) : null}

          {outboxQuery.data && outboxQuery.data.items.length === 0 ? (
            <EmptyState title="No email attempts" description="Outbox is empty." />
          ) : null}

          {outboxQuery.data && outboxQuery.data.items.length > 0 ? (
            <div className="overflow-x-auto rounded-2xl border border-slate-200 bg-white">
              <table className="min-w-full divide-y divide-slate-200 text-sm">
                <thead className="bg-slate-50">
                  <tr>
                    <th className="px-4 py-3 text-left font-medium text-slate-600">Recipient</th>
                    <th className="px-4 py-3 text-left font-medium text-slate-600">Subject</th>
                    <th className="px-4 py-3 text-left font-medium text-slate-600">Mode</th>
                    <th className="px-4 py-3 text-left font-medium text-slate-600">Status</th>
                    <th className="px-4 py-3 text-left font-medium text-slate-600">Attempts</th>
                    <th className="px-4 py-3 text-left font-medium text-slate-600">Error</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {outboxQuery.data.items.map((message) => (
                    <tr key={message.id}>
                      <td className="px-4 py-3 text-slate-700">{message.toAddress}</td>
                      <td className="px-4 py-3 text-slate-700">{message.subject}</td>
                      <td className="px-4 py-3 text-slate-700">{message.mode}</td>
                      <td className="px-4 py-3">
                        <StatusBadge
                          status={
                            message.status === 'FAILED'
                              ? 'REJECTED'
                              : message.status === 'SENT' || message.status === 'SIMULATED'
                                ? 'COMPLETED'
                                : 'PENDING'
                          }
                        />
                        <span className="ml-2 text-xs text-slate-500">{message.status}</span>
                      </td>
                      <td className="px-4 py-3 text-slate-700">{message.attemptCount}</td>
                      <td className="px-4 py-3 text-xs text-rose-600">{message.lastError ?? '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : null}
        </div>
      ) : null}

      {notificationsQuery.data && notificationsQuery.data.items.length > 0 ? (
        <div className="space-y-3">
          {notificationsQuery.data.items.map((notification) => (
            <div
              key={notification.id}
              className={`rounded-2xl border p-4 ${
                notification.isRead
                  ? 'border-slate-200 bg-white/60'
                  : 'border-sky-200 bg-sky-50/60'
              }`}
            >
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div>
                  <p className="font-medium text-slate-900">{notification.title}</p>
                  <p className="mt-1 text-sm text-slate-700">{notification.body}</p>
                  <p className="mt-2 text-xs text-slate-500">
                    {notification.type} · {formatDate(notification.createdAtUtc)}
                  </p>
                </div>
                <div className="flex items-center gap-2">
                  <StatusBadge status={notification.isRead ? 'COMPLETED' : 'PENDING'} />
                  {!notification.isRead ? (
                    <button
                      type="button"
                      onClick={() => markReadMutation.mutate(notification.id)}
                      className="text-sm text-sky-700 hover:underline"
                    >
                      Mark read
                    </button>
                  ) : null}
                </div>
              </div>
            </div>
          ))}
        </div>
      ) : null}
    </div>
  )
}