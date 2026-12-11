import { NavLink, Outlet } from 'react-router-dom'
import { useAuth } from '../features/auth/AuthContext'
import { FINANCE_ROLES, REPORT_ROLES, ROLE, hasAnyRole } from '../lib/roles'

export function AppShell() {
  const { user } = useAuth()
  const roles = user?.roles ?? []
  const canFinance = hasAnyRole(roles, FINANCE_ROLES)
  const canViewReports = hasAnyRole(roles, REPORT_ROLES)
  const isAdmin = roles.includes(ROLE.admin)

  const links = [
    { to: '/app', label: 'Dashboard' },
    { to: '/purchase-requests', label: 'Requests' },
    { to: '/approvals', label: 'Approvals' },
    { to: '/vendors', label: 'Vendors' },
    { to: '/rfqs', label: 'RFQs' },
    { to: '/purchase-orders', label: 'Purchase orders' },
    { to: '/goods-receipts', label: 'Receipts' },
    { to: '/invoices', label: 'Invoices' },
    ...(canFinance ? [{ to: '/payments', label: 'Payments' }] : []),
    ...(canFinance ? [{ to: '/payables', label: 'Payables' }] : []),
    ...(canViewReports ? [{ to: '/reports', label: 'Reports' }] : []),
    ...(canViewReports ? [{ to: '/reports/scorecards', label: 'Scorecards' }] : []),
    ...(canViewReports ? [{ to: '/budgets', label: 'Budgets' }] : []),
    { to: '/assistant', label: 'Assistant' },
    { to: '/notifications', label: 'Notifications' },
    { to: '/delegations', label: 'Delegations' },
    { to: '/profile', label: 'Profile' },
    ...(isAdmin ? [{ to: '/audit-logs', label: 'Audit logs' }] : []),
    ...(isAdmin ? [{ to: '/ai-usage', label: 'AI usage' }] : []),
    ...(isAdmin ? [{ to: '/admin/users', label: 'Users' }] : []),
    ...(isAdmin ? [{ to: '/admin/approval-rules', label: 'Approval rules' }] : []),
    ...(isAdmin ? [{ to: '/admin/departments', label: 'Departments' }] : []),
  ]

  return (
    <div>
      <div className="border-b border-slate-200 bg-white/70">
        <nav
          aria-label="Sections"
          className="mx-auto flex max-w-6xl flex-wrap gap-1 px-4 py-2 text-sm"
        >
          {links.map((link) => (
            <NavLink
              key={link.to}
              to={link.to}
              end={link.to === '/app'}
              className={({ isActive }) =>
                `whitespace-nowrap rounded-lg px-3 py-1.5 ${
                  isActive
                    ? 'bg-sky-100 font-medium text-sky-900'
                    : 'text-slate-600 hover:bg-slate-100 hover:text-slate-900'
                }`
              }
            >
              {link.label}
            </NavLink>
          ))}
        </nav>
      </div>

      <main className="mx-auto max-w-6xl px-6 py-10">
        <Outlet />
      </main>
    </div>
  )
}
