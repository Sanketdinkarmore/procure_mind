export type UserProfile = {
  id: string
  email: string
  firstName: string
  lastName: string
  departmentId: string | null
  isActive: boolean
  roles: string[]
}

export type AuthTokensResponse = {
  accessToken: string
  refreshToken: string
  accessTokenExpiresAtUtc: string
  user: UserProfile
}

export type LoginRequest = {
  email: string
  password: string
}
