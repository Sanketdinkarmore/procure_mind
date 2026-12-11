import { Navigate, Outlet } from 'react-router-dom'
import { useAuth } from '../features/auth/AuthContext'

type Props = {
  roles: string[]
}

/**
 * Keeps routes the API restricts to certain roles out of reach in the UI, so a
 * user never lands on a page whose every action would return 403.
 */
export function RoleRoute({ roles }: Props) {
  const { user } = useAuth()
  const allowed = user?.roles.some((role) => roles.includes(role)) ?? false

  if (!allowed) {
    return <Navigate to="/app" replace />
  }

  return <Outlet />
}
