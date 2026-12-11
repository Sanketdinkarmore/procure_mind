import { apiRequest } from '../../lib/api'
import type { AuthTokensResponse, LoginRequest, UserProfile } from '../../types/auth'

export function login(request: LoginRequest) {
  return apiRequest<AuthTokensResponse>('/api/v1/auth/login', {
    method: 'POST',
    body: request,
  })
}

export function refresh(refreshToken: string) {
  return apiRequest<AuthTokensResponse>('/api/v1/auth/refresh', {
    method: 'POST',
    body: { refreshToken },
  })
}

export function logout(refreshToken: string, accessToken: string) {
  return apiRequest<void>('/api/v1/auth/logout', {
    method: 'POST',
    body: { refreshToken },
    token: accessToken,
  })
}

export function forgotPassword(email: string) {
  return apiRequest<{ message: string }>('/api/v1/auth/forgot-password', {
    method: 'POST',
    body: { email },
  })
}

export function resetPassword(email: string, token: string, newPassword: string) {
  return apiRequest<void>('/api/v1/auth/reset-password', {
    method: 'POST',
    body: { email, token, newPassword },
  })
}

export function getMe(accessToken: string) {
  return apiRequest<UserProfile>('/api/v1/auth/me', {
    token: accessToken,
  })
}
