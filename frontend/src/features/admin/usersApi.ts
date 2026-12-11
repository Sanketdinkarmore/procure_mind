import { apiRequest } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'
import type { CreateUserInput, Department, UpdateUserInput, User } from '../../types/users'

function token() {
  return getAccessToken()
}

export function listUsers() {
  return apiRequest<User[]>('/api/v1/users', { token: token() })
}

export function listDepartments() {
  return apiRequest<Department[]>('/api/v1/departments', { token: token() })
}

export function createUser(input: CreateUserInput) {
  return apiRequest<User>('/api/v1/users', {
    method: 'POST',
    body: input,
    token: token(),
  })
}

export function updateUser(id: string, input: UpdateUserInput) {
  return apiRequest<User>(`/api/v1/users/${id}`, {
    method: 'PUT',
    body: input,
    token: token(),
  })
}

export function setUserRoles(id: string, roles: string[]) {
  return apiRequest<User>(`/api/v1/users/${id}/roles`, {
    method: 'PUT',
    body: { roles },
    token: token(),
  })
}

export function setUserActive(id: string, isActive: boolean) {
  return apiRequest<User>(`/api/v1/users/${id}/status`, {
    method: 'PATCH',
    body: { isActive },
    token: token(),
  })
}
