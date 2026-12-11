import {
  createContext,
  useCallback,
  useContext,
  useMemo,
  useState,
  type ReactNode,
} from 'react'
import {
  clearAuthSession,
  getAccessToken,
  getRefreshToken,
  getStoredUser,
  saveAuthSession,
} from '../../lib/authStorage'
import type { LoginRequest, UserProfile } from '../../types/auth'
import { getMe, login as loginRequest, logout as logoutRequest } from './authApi'

type AuthContextValue = {
  user: UserProfile | null
  accessToken: string | null
  isAuthenticated: boolean
  login: (request: LoginRequest) => Promise<void>
  logout: () => Promise<void>
  refreshProfile: () => Promise<void>
}

const AuthContext = createContext<AuthContextValue | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<UserProfile | null>(() => getStoredUser())
  const [accessToken, setAccessToken] = useState<string | null>(() => getAccessToken())

  const login = useCallback(async (request: LoginRequest) => {
    const session = await loginRequest(request)
    saveAuthSession(session)
    setAccessToken(session.accessToken)
    setUser(session.user)
  }, [])

  const logout = useCallback(async () => {
    const token = getAccessToken()
    const refreshToken = getRefreshToken()

    // Clear the local session first so sign-out is immediate even if the API call hangs.
    clearAuthSession()
    setAccessToken(null)
    setUser(null)

    if (token && refreshToken) {
      try {
        await logoutRequest(refreshToken, token)
      } catch {
        // The refresh token is already revoked locally; nothing else to do.
      }
    }
  }, [])

  const refreshProfile = useCallback(async () => {
    const token = getAccessToken()
    if (!token) {
      setUser(null)
      setAccessToken(null)
      return
    }

    const profile = await getMe(token)
    setUser(profile)
    setAccessToken(token)
  }, [])

  const value = useMemo(
    () => ({
      user,
      accessToken,
      isAuthenticated: Boolean(user && accessToken),
      login,
      logout,
      refreshProfile,
    }),
    [user, accessToken, login, logout, refreshProfile],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth() {
  const context = useContext(AuthContext)
  if (!context) {
    throw new Error('useAuth must be used within AuthProvider')
  }
  return context
}
