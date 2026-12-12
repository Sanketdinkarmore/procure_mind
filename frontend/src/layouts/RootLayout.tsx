import { Link, Outlet, useLocation } from 'react-router-dom'
import { useAuth } from '../features/auth/AuthContext'
import { NotificationBell } from '../components/NotificationBell'

export function RootLayout() {
  const { isAuthenticated, user, logout } = useAuth()
  const { pathname } = useLocation()

  // The public landing page brings its own navigation and footer.
  if (pathname === '/') {
    return <Outlet />
  }

  return (
    <div className="min-h-screen bg-gradient-to-br from-slate-100 via-sky-50 to-slate-200">
      <header className="border-b border-slate-200/80 bg-white/70 backdrop-blur">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-4 px-6 py-4">
          <Link to={isAuthenticated ? '/app' : '/'} className="block">
            <p className="text-xs font-semibold uppercase tracking-[0.2em] text-sky-700">
              ProcureMind AI
            </p>
            <p className="text-sm text-slate-500">
              {isAuthenticated ? user?.email : 'Procurement & vendor intelligence'}
            </p>
          </Link>

          <nav className="flex flex-wrap items-center gap-4 text-sm font-medium">
            {isAuthenticated ? (
              <>
                <NotificationBell />
                <button
                  type="button"
                  onClick={() => void logout()}
                  className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-slate-700 hover:bg-slate-50"
                >
                  Sign out
                </button>
              </>
            ) : (
              <Link className="text-sky-800 hover:text-sky-950" to="/login">
                Sign in
              </Link>
            )}
            {/* Local Swagger only. The deployed site has no port 5080. */}
            {import.meta.env.DEV ? (
              <a
                className="text-slate-700 hover:text-sky-800"
                href="http://localhost:5080/swagger"
                target="_blank"
                rel="noreferrer"
              >
                API Docs
              </a>
            ) : null}
          </nav>
        </div>
      </header>
      <Outlet />
    </div>
  )
}
