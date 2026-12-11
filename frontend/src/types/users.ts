export type Department = {
  id: string
  name: string
  code: string
  managerUserId: string | null
  isActive: boolean
  createdAtUtc: string
}

export type User = {
  id: string
  email: string
  firstName: string
  lastName: string
  departmentId: string | null
  isActive: boolean
  createdAtUtc: string
  roles: string[]
}

export type CreateUserInput = {
  email: string
  password: string
  firstName: string
  lastName: string
  departmentId: string | null
  roles: string[]
}

export type UpdateUserInput = {
  firstName: string
  lastName: string
  departmentId: string | null
}

export const USER_ROLES = [
  'Requester',
  'DepartmentManager',
  'ProcurementOfficer',
  'FinanceOfficer',
  'Admin',
] as const
