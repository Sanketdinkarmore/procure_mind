/**
 * The role names the API uses, and the role groups that match its
 * [Authorize(Roles = …)] rules. Keep these in step with RoleNames on the server:
 * a group here that is wider than the API's only brings the 403 back into the UI.
 */
export const ROLE = {
  admin: 'Admin',
  procurement: 'ProcurementOfficer',
  finance: 'FinanceOfficer',
  manager: 'DepartmentManager',
  requester: 'Requester',
} as const

/** Vendors, RFQs, quotations, vendor selection, purchase-order lifecycle, receipts. */
export const MANAGE_ROLES: string[] = [ROLE.admin, ROLE.procurement]

/** Approving a purchase order or handling an invoice and its payments. */
export const FINANCE_ROLES: string[] = [ROLE.admin, ROLE.finance]

/** The purchase-request approval queue (the API routes each step to a required role). */
export const APPROVER_ROLES: string[] = [ROLE.admin, ROLE.manager]

/** Spending and vendor-performance reports. */
export const REPORT_ROLES: string[] = [ROLE.admin, ROLE.procurement, ROLE.finance, ROLE.manager]

export function hasAnyRole(roles: string[] | undefined, allowed: string[]) {
  return roles?.some((role) => allowed.includes(role)) ?? false
}
