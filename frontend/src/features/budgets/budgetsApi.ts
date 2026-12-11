import { apiRequest } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import type { BudgetInput, BudgetPosition, DepartmentBudget } from '../../types/budgets'

export function listBudgetPositions(fiscalYear: number) {
  return apiRequest<BudgetPosition[]>(
    `/api/v1/department-budgets/positions?fiscalYear=${fiscalYear}`,
    { token: getAccessToken() },
  )
}

export function listBudgets(fiscalYear: number) {
  return apiRequest<DepartmentBudget[]>(
    `/api/v1/department-budgets?fiscalYear=${fiscalYear}`,
    { token: getAccessToken() },
  )
}

export function createBudget(input: BudgetInput) {
  return apiRequest<DepartmentBudget>('/api/v1/department-budgets', {
    method: 'POST',
    body: input,
    token: getAccessToken(),
  })
}

export function updateBudget(id: string, amount: number, notes: string | null) {
  return apiRequest<DepartmentBudget>(`/api/v1/department-budgets/${id}`, {
    method: 'PUT',
    body: { amount, notes },
    token: getAccessToken(),
  })
}

export function deleteBudget(id: string) {
  return apiRequest<void>(`/api/v1/department-budgets/${id}`, {
    method: 'DELETE',
    token: getAccessToken(),
  })
}
