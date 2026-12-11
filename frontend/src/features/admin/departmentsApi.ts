import { apiRequest } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import type { Department } from '../../types/users'

export type DepartmentInput = {
  name: string
  code: string
  managerUserId: string | null
}

export function listDepartments() {
  return apiRequest<Department[]>('/api/v1/departments', { token: getAccessToken() })
}

export function createDepartment(input: DepartmentInput) {
  return apiRequest<Department>('/api/v1/departments', {
    method: 'POST',
    body: input,
    token: getAccessToken(),
  })
}

export function updateDepartment(id: string, input: DepartmentInput & { isActive: boolean }) {
  return apiRequest<Department>(`/api/v1/departments/${id}`, {
    method: 'PUT',
    body: input,
    token: getAccessToken(),
  })
}
