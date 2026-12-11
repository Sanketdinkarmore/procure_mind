import { Link } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { APPROVER_ROLES, FINANCE_ROLES, REPORT_ROLES, ROLE, hasAnyRole } from '../../lib/roles'

export function DashboardPage() {
  const { user } = useAuth()
  const canApprove = hasAnyRole(user?.roles, APPROVER_ROLES)
  const isAdmin = user?.roles.includes(ROLE.admin) ?? false
  const canFinance = hasAnyRole(user?.roles, FINANCE_ROLES)
  const canViewReports = hasAnyRole(user?.roles, REPORT_ROLES)

  const workspace = [
    { to: '/vendors', title: 'Vendors', description: 'Supplier directory, contacts and performance history.' },
    { to: '/rfqs', title: 'RFQs', description: 'Request quotes, receive supplier responses and compare offers.' },
    { to: '/purchase-orders', title: 'Purchase orders', description: 'Approved orders, revisions and supplier communications.' },
    { to: '/goods-receipts', title: 'Goods receipts', description: 'Deliveries, partial receipts and damaged or rejected units.' },
    { to: '/invoices', title: 'Invoices', description: 'Extraction, three-way matching, approvals and payments.' },
    ...(canFinance
      ? [{ to: '/payments', title: 'Payments', description: 'Payment register with references and remaining balances.' }]
      : []),
    ...(canViewReports
      ? [{ to: '/reports', title: 'Reports', description: 'Spending, vendor performance and discrepancy reports with exports.' }]
      : []),
    { to: '/assistant', title: 'AI assistant', description: 'Ask authorised questions about requests, orders, invoices and spend.' },
    ...(isAdmin
      ? [{ to: '/audit-logs', title: 'Audit logs', description: 'Append-only trail of security and procurement actions.' }]
      : []),
  ]

  return (
    <div>
      <div>
        <h1 className="text-3xl font-semibold text-slate-900">Welcome back</h1>
        <p className="mt-2 text-slate-600">
          {user?.firstName} {user?.lastName} · {user?.email}
        </p>
      </div>

      <div className="mt-8 grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <Link
          to="/purchase-requests"
          className="rounded-2xl border border-slate-200 bg-white/80 p-6 transition hover:border-sky-300 hover:bg-white"
        >
          <p className="text-sm font-semibold uppercase tracking-wide text-sky-700">
            Purchase requests
          </p>
          <p className="mt-2 text-sm text-slate-600">
            Create requests, add line items and follow approval status.
          </p>
        </Link>

        <Link
          to="/purchase-requests/new"
          className="rounded-2xl border border-slate-200 bg-white/80 p-6 transition hover:border-sky-300 hover:bg-white"
        >
          <p className="text-sm font-semibold uppercase tracking-wide text-sky-700">
            New request
          </p>
          <p className="mt-2 text-sm text-slate-600">
            Start a draft purchase request with estimated pricing.
          </p>
        </Link>

        {canApprove ? (
          <Link
            to="/approvals"
            className="rounded-2xl border border-slate-200 bg-white/80 p-6 transition hover:border-sky-300 hover:bg-white"
          >
            <p className="text-sm font-semibold uppercase tracking-wide text-sky-700">
              Approvals
            </p>
            <p className="mt-2 text-sm text-slate-600">
              Review requests waiting for your decision at the current step.
            </p>
          </Link>
        ) : null}

        {isAdmin ? (
          <>
            <Link
              to="/admin/users"
              className="rounded-2xl border border-slate-200 bg-white/80 p-6 transition hover:border-sky-300 hover:bg-white"
            >
              <p className="text-sm font-semibold uppercase tracking-wide text-sky-700">
                Users
              </p>
              <p className="mt-2 text-sm text-slate-600">
                Create accounts, assign departments and roles, and control access.
              </p>
            </Link>

            <Link
              to="/admin/approval-rules"
              className="rounded-2xl border border-slate-200 bg-white/80 p-6 transition hover:border-sky-300 hover:bg-white"
            >
              <p className="text-sm font-semibold uppercase tracking-wide text-sky-700">
                Approval rules
              </p>
              <p className="mt-2 text-sm text-slate-600">
                Edit the amount bands and approval steps that route new requests.
              </p>
            </Link>
          </>
        ) : null}
      </div>

      <section className="mt-8">
        <h2 className="text-lg font-medium text-slate-900">Workspace</h2>
        <div className="mt-3 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
          {workspace.map((item) => (
            <Link
              key={item.to}
              to={item.to}
              className="rounded-xl border border-slate-200 bg-white/80 p-4 transition hover:border-sky-300 hover:bg-white"
            >
              <p className="text-sm font-semibold text-slate-800">{item.title}</p>
              <p className="mt-1 text-sm text-slate-600">{item.description}</p>
            </Link>
          ))}
        </div>
      </section>

      <section className="mt-8 rounded-2xl border border-slate-200 bg-white/80 p-6">
        <h2 className="text-lg font-medium text-slate-900">Roles</h2>
        <ul className="mt-3 flex flex-wrap gap-2">
          {user?.roles.map((role) => (
            <li
              key={role}
              className="rounded-full bg-sky-100 px-3 py-1 text-sm font-medium text-sky-900"
            >
              {role}
            </li>
          ))}
        </ul>
      </section>
    </div>
  )
}
