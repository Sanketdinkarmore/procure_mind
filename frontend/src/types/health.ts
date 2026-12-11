export type HealthState = 'checking' | 'healthy' | 'unhealthy' | 'unreachable'

export type ApiRootResponse = {
  product: string
  status: string
  docs: string
}
