import { useEffect, useState } from 'react'
import { getHealthStatus } from '../lib/api'
import type { HealthState } from '../types/health'

export function useApiHealth() {
  const [health, setHealth] = useState<HealthState>('checking')
  const [message, setMessage] = useState('Checking API health…')

  useEffect(() => {
    let cancelled = false

    async function checkHealth() {
      try {
        const response = await getHealthStatus()
        if (cancelled) return

        if (response.ok) {
          setHealth('healthy')
          setMessage('API and database are reachable.')
          return
        }

        setHealth('unhealthy')
        setMessage(`Health check returned HTTP ${response.status}.`)
      } catch {
        if (cancelled) return
        setHealth('unreachable')
        setMessage('Could not reach the API. Start the backend on port 5080.')
      }
    }

    void checkHealth()
    return () => {
      cancelled = true
    }
  }, [])

  return { health, message }
}
