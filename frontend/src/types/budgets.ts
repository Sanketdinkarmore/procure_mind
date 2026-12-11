export type DepartmentBudget = {
  id: string
  departmentId: string
  departmentName: string
  fiscalYear: number
  currencyCode: string
  amount: number
  notes: string | null
  createdAtUtc: string
  updatedAtUtc: string | null
}

export type BudgetPosition = {
  budgetId: string | null
  departmentId: string
  departmentName: string
  fiscalYear: number
  currencyCode: string
  budgetAmount: number
  committedAmount: number
  paidAmount: number
  pendingRequestAmount: number
  availableAmount: number
  utilisationPercent: number
}

export type BudgetInput = {
  departmentId: string
  fiscalYear: number
  currencyCode: string
  amount: number
  notes: string | null
}
