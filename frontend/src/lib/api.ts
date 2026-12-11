import { clearAuthSession, getRefreshToken, saveAuthSession } from './authStorage'

// Same-origin by default: the dev server proxies /api, so the app works on
// localhost and 127.0.0.1 without CORS, and can be pointed elsewhere with
// VITE_API_BASE_URL when needed.
export const API_BASE = (import.meta.env.VITE_API_BASE_URL as string | undefined) ?? ''

let refreshPromise: Promise<string | null> | null = null

async function refreshAccessToken(): Promise<string | null> {
  if (refreshPromise) return refreshPromise
  refreshPromise = (async () => {
    const refreshToken = getRefreshToken()
    if (!refreshToken) return null
    try {
      const response = await fetch(`${API_BASE}/api/v1/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken }),
      })
      if (!response.ok) {
        clearAuthSession()
        return null
      }
      const data = (await response.json()) as {
        accessToken: string
        refreshToken: string
        user: unknown
      }
      saveAuthSession(data as never)
      return data.accessToken
    } catch {
      return null
    }
  })().finally(() => {
    refreshPromise = null
  })
  return refreshPromise
}

export class ApiError extends Error {
  status: number

  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

type RequestOptions = {
  method?: string
  body?: unknown
  token?: string | null
}

async function doFetch(path: string, options: RequestOptions, token: string | null) {
  const headers: Record<string, string> = {
    'Content-Type': 'application/json',
  }
  if (token) {
    headers.Authorization = `Bearer ${token}`
  }
  return fetch(`${API_BASE}${path}`, {
    method: options.method ?? 'GET',
    headers,
    body: options.body === undefined ? undefined : JSON.stringify(options.body),
  })
}

export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  let token = options.token ?? null
  let response = await doFetch(path, options, token)

  // Attempt a single token refresh on 401 when we have a session.
  if (response.status === 401 && (token || getRefreshToken())) {
    const newToken = await refreshAccessToken()
    if (newToken) {
      token = newToken
      response = await doFetch(path, options, token)
    } else if (typeof window !== 'undefined') {
      window.location.href = '/login'
      throw new ApiError(401, 'Session expired. Please sign in again.')
    }
  }

  if (response.status === 204) {
    return undefined as T
  }

  const text = await response.text()
  const data = text ? JSON.parse(text) : null

  if (!response.ok) {
    const validationMessage = data?.errors
      ? (Object.values(data.errors as Record<string, string[]>).flat()[0] as string | undefined)
      : undefined
    const message =
      validationMessage ?? data?.detail ?? data?.title ?? `Request failed (${response.status})`
    throw new ApiError(response.status, message)
  }

  return data as T
}

async function doFetchForm(path: string, body: FormData, token: string | null) {
  const headers: Record<string, string> = {}
  if (token) {
    headers.Authorization = `Bearer ${token}`
  }
  return fetch(`${API_BASE}${path}`, { method: 'POST', headers, body })
}

async function doFetchBlob(path: string, token: string | null) {
  const headers: Record<string, string> = {}
  if (token) {
    headers.Authorization = `Bearer ${token}`
  }
  return fetch(`${API_BASE}${path}`, { headers })
}

export async function apiUpload<T>(
  path: string,
  form: FormData,
  token: string | null,
): Promise<T> {
  let activeToken = token
  let response = await doFetchForm(path, form, activeToken)

  if (response.status === 401 && (activeToken || getRefreshToken())) {
    const newToken = await refreshAccessToken()
    if (newToken) {
      activeToken = newToken
      response = await doFetchForm(path, form, activeToken)
    }
  }

  const text = await response.text()
  const data = text ? JSON.parse(text) : null

  if (!response.ok) {
    const validationMessage = data?.errors
      ? (Object.values(data.errors as Record<string, string[]>).flat()[0] as string | undefined)
      : undefined
    const message =
      validationMessage ?? data?.detail ?? data?.title ?? `Upload failed (${response.status})`
    throw new ApiError(response.status, message)
  }

  return data as T
}

export async function apiDownload(path: string, token: string | null): Promise<Blob> {
  let activeToken = token
  let response = await doFetchBlob(path, activeToken)

  if (response.status === 401 && (activeToken || getRefreshToken())) {
    const newToken = await refreshAccessToken()
    if (newToken) {
      activeToken = newToken
      response = await doFetchBlob(path, activeToken)
    }
  }

  if (!response.ok) {
    throw new ApiError(response.status, `Download failed (${response.status})`)
  }

  return response.blob()
}

export async function getHealthStatus(): Promise<Response> {
  return fetch('/health')
}