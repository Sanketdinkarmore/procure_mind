import { useState } from 'react'
import { Link } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { formatDate } from '../lib/format'
import { useAuth } from '../features/auth/AuthContext'
import {
  getUnreadCount,
  listNotifications,
  markNotificationRead,
} from '../features/notifications/notificationsApi'

export function NotificationBell() {
  const queryClient = useQueryClient()
  const { accessToken } = useAuth()
  const [open, setOpen] = useState(false)

  // Wait for the restored session: firing without a token earns a 401 on every page load.
  const unreadQuery = useQuery({
    queryKey: ['notifications', { unreadCount: true }],
    queryFn: () => getUnreadCount(accessToken),
    enabled: Boolean(accessToken),
    refetchInterval: 30000,
  })

  const recentQuery = useQuery({
    queryKey: ['notifications', { recent: true }],
    queryFn: () => listNotifications(false, 1, 5),
    enabled: open && Boolean(accessToken),
  })

  const markReadMutation = useMutation({
    mutationFn: (id: string) => markNotificationRead(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['notifications'] })
    },
  })

  const unreadCount = unreadQuery.data?.count ?? 0

  return (
    <div className="relative">
      <button
        type="button"
        onClick={() => setOpen((value) => !value)}
        className="relative rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-slate-700 hover:bg-slate-50"
        aria-label="Notifications"
      >
        🔔
        {unreadCount > 0 ? (
          <span className="absolute -right-1 -top-1 flex h-5 min-w-5 items-center justify-center rounded-full bg-rose-600 px-1 text-xs font-semibold text-white">
            {unreadCount > 9 ? '9+' : unreadCount}
          </span>
        ) : null}
      </button>

      {open ? (
        <div className="absolute left-0 top-full z-30 mt-2 max-h-96 w-[calc(100vw-3rem)] overflow-y-auto rounded-2xl border border-slate-200 bg-white p-3 shadow-lg sm:left-auto sm:right-0 sm:w-80">
          <div className="mb-2 flex items-center justify-between">
            <p className="text-sm font-semibold text-slate-900">Notifications</p>
            <Link
              to="/notifications"
              onClick={() => setOpen(false)}
              className="text-xs text-sky-700 hover:underline"
            >
              View all
            </Link>
          </div>

          {recentQuery.isPending ? (
            <p className="py-4 text-center text-sm text-slate-500">Loading…</p>
          ) : null}

          {recentQuery.data && recentQuery.data.items.length === 0 ? (
            <p className="py-4 text-center text-sm text-slate-500">All caught up.</p>
          ) : null}

          <div className="space-y-2">
            {recentQuery.data?.items.map((notification) => (
              <div
                key={notification.id}
                className={`rounded-xl border p-3 ${notification.isRead ? 'border-slate-200 bg-white' : 'border-sky-200 bg-sky-50/60'}`}
              >
                <p className="text-sm font-medium text-slate-900">{notification.title}</p>
                <p className="mt-1 text-xs text-slate-600">{notification.body}</p>
                <div className="mt-2 flex items-center justify-between">
                  <span className="text-xs text-slate-400">{formatDate(notification.createdAtUtc)}</span>
                  {!notification.isRead ? (
                    <button
                      type="button"
                      onClick={() => markReadMutation.mutate(notification.id)}
                      className="text-xs text-sky-700 hover:underline"
                    >
                      Mark read
                    </button>
                  ) : null}
                </div>
              </div>
            ))}
          </div>
        </div>
      ) : null}
    </div>
  )
}