import { createBrowserRouter } from 'react-router-dom'
import { ApprovalRulesPage } from '../features/admin/ApprovalRulesPage'
import { DepartmentsPage } from '../features/admin/DepartmentsPage'
import { UsersPage } from '../features/admin/UsersPage'
import { ForgotPasswordPage } from '../features/auth/ForgotPasswordPage'
import { LoginPage } from '../features/auth/LoginPage'
import { ResetPasswordPage } from '../features/auth/ResetPasswordPage'
import { DashboardPage } from '../features/foundation/DashboardPage'
import { LandingPage } from '../features/landing/LandingPage'
import { ApprovalsPage } from '../features/procurement/ApprovalsPage'
import { PurchaseRequestDetailPage } from '../features/procurement/PurchaseRequestDetailPage'
import { PurchaseRequestFormPage } from '../features/procurement/PurchaseRequestFormPage'
import { PurchaseRequestsPage } from '../features/procurement/PurchaseRequestsPage'
import { VendorDetailPage } from '../features/vendors/VendorDetailPage'
import { VendorFormPage } from '../features/vendors/VendorFormPage'
import { VendorsPage } from '../features/vendors/VendorsPage'
import { NotificationsPage } from '../features/notifications/NotificationsPage'
import { RfqCreatePage } from '../features/rfqs/RfqCreatePage'
import { RfqDetailPage } from '../features/rfqs/RfqDetailPage'
import { RfqsPage } from '../features/rfqs/RfqsPage'
import { VendorComparisonPage } from '../features/comparison/VendorComparisonPage'
import { InvoiceDetailPage } from '../features/invoices/InvoiceDetailPage'
import { InvoicesPage } from '../features/invoices/InvoicesPage'
import { ReportsPage } from '../features/reports/ReportsPage'
import { AssistantPage } from '../features/assistant/AssistantPage'
import { AiUsagePage } from '../features/ai/AiUsagePage'
import { AuditLogsPage } from '../features/admin/AuditLogsPage'
import { BudgetsPage } from '../features/budgets/BudgetsPage'
import { DelegationsPage } from '../features/delegations/DelegationsPage'
import { PayablesAgingPage } from '../features/invoices/PayablesAgingPage'
import { ProfilePage } from '../features/profile/ProfilePage'
import { VendorScorecardsPage } from '../features/reports/VendorScorecardsPage'
import { GoodsReceiptsPage } from '../features/goods-receipts/GoodsReceiptsPage'
import { PaymentsPage } from '../features/payments/PaymentsPage'
import { PurchaseOrderDetailPage } from '../features/purchase-orders/PurchaseOrderDetailPage'
import { PurchaseOrdersPage } from '../features/purchase-orders/PurchaseOrdersPage'
import { QuotationCreatePage } from '../features/quotations/QuotationCreatePage'
import { QuotationDetailPage } from '../features/quotations/QuotationDetailPage'
import { AppShell } from '../layouts/AppShell'
import { RootLayout } from '../layouts/RootLayout'
import { ProtectedRoute } from './ProtectedRoute'
import { RoleRoute } from './RoleRoute'
import { MANAGE_ROLES, REPORT_ROLES, FINANCE_ROLES, ROLE } from '../lib/roles'

export const router = createBrowserRouter([
  {
    path: '/',
    element: <RootLayout />,
    children: [
      {
        index: true,
        element: <LandingPage />,
      },
      {
        path: 'login',
        element: <LoginPage />,
      },
      {
        path: 'forgot-password',
        element: <ForgotPasswordPage />,
      },
      {
        path: 'reset-password',
        element: <ResetPasswordPage />,
      },
      {
        element: <ProtectedRoute />,
        children: [
          {
            element: <AppShell />,
            children: [
              {
                path: 'app',
                element: <DashboardPage />,
              },
              {
                path: 'purchase-requests',
                element: <PurchaseRequestsPage />,
              },
              {
                path: 'purchase-requests/new',
                element: <PurchaseRequestFormPage />,
              },
              {
                path: 'purchase-requests/:id',
                element: <PurchaseRequestDetailPage />,
              },
              {
                path: 'purchase-requests/:id/edit',
                element: <PurchaseRequestFormPage />,
              },
              {
                path: 'approvals',
                element: <ApprovalsPage />,
              },
              {
                path: 'vendors',
                element: <VendorsPage />,
              },
              {
                element: <RoleRoute roles={MANAGE_ROLES} />,
                children: [
                  {
                    path: 'vendors/new',
                    element: <VendorFormPage />,
                  },
                  {
                    path: 'vendors/:id/edit',
                    element: <VendorFormPage />,
                  },
                ],
              },
              {
                path: 'vendors/:id',
                element: <VendorDetailPage />,
              },
              {
                path: 'rfqs',
                element: <RfqsPage />,
              },
              {
                element: <RoleRoute roles={MANAGE_ROLES} />,
                children: [
                  {
                    path: 'rfqs/new',
                    element: <RfqCreatePage />,
                  },
                  {
                    path: 'rfqs/:rfqId/quotations/new',
                    element: <QuotationCreatePage />,
                  },
                ],
              },
              {
                path: 'rfqs/:id',
                element: <RfqDetailPage />,
              },
              {
                path: 'quotations/:id',
                element: <QuotationDetailPage />,
              },
              {
                path: 'quotation-comparison/:rfqId',
                element: <VendorComparisonPage />,
              },
              {
                path: 'purchase-orders',
                element: <PurchaseOrdersPage />,
              },
              {
                path: 'purchase-orders/:id',
                element: <PurchaseOrderDetailPage />,
              },
              {
                path: 'invoices',
                element: <InvoicesPage />,
              },
              {
                path: 'invoices/:id',
                element: <InvoiceDetailPage />,
              },
              {
                element: <RoleRoute roles={FINANCE_ROLES} />,
                children: [
                  {
                    path: 'payments',
                    element: <PaymentsPage />,
                  },
                  {
                    path: 'payables',
                    element: <PayablesAgingPage />,
                  },
                ],
              },
              {
                path: 'goods-receipts',
                element: <GoodsReceiptsPage />,
              },
              {
                element: <RoleRoute roles={REPORT_ROLES} />,
                children: [
                  {
                    path: 'reports',
                    element: <ReportsPage />,
                  },
                  {
                    path: 'reports/scorecards',
                    element: <VendorScorecardsPage />,
                  },
                  {
                    path: 'budgets',
                    element: <BudgetsPage />,
                  },
                ],
              },
              {
                path: 'delegations',
                element: <DelegationsPage />,
              },
              {
                path: 'profile',
                element: <ProfilePage />,
              },
              {
                path: 'assistant',
                element: <AssistantPage />,
              },
              {
                element: <RoleRoute roles={[ROLE.admin]} />,
                children: [
                  {
                    path: 'ai-usage',
                    element: <AiUsagePage />,
                  },
                ],
              },
              {
                path: 'notifications',
                element: <NotificationsPage />,
              },
              {
                element: <RoleRoute roles={[ROLE.admin]} />,
                children: [
                  {
                    path: 'admin/users',
                    element: <UsersPage />,
                  },
                  {
                    path: 'admin/approval-rules',
                    element: <ApprovalRulesPage />,
                  },
                  {
                    path: 'settings/users',
                    element: <UsersPage />,
                  },
                  {
                    path: 'settings/approval-rules',
                    element: <ApprovalRulesPage />,
                  },
                  {
                    path: 'settings/departments',
                    element: <DepartmentsPage />,
                  },
                  {
                    path: 'admin/departments',
                    element: <DepartmentsPage />,
                  },
                  {
                    path: 'audit-logs',
                    element: <AuditLogsPage />,
                  },
                ],
              },
            ],
          },
        ],
      },
    ],
  },
])
