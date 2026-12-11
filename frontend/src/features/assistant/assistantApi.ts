import { API_BASE, ApiError } from '../../lib/api'
import { getAccessToken } from '../../lib/authStorage'

export type AssistantResponse = {
  tool: string
  answer: string
  data: unknown
}

export async function askAssistant(question: string) {
  const response = await fetch(`${API_BASE}/api/v1/assistant/ask`, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${getAccessToken() ?? ''}`,
    },
    body: JSON.stringify({ question }),
  })
  if (!response.ok) throw new ApiError(response.status, await response.text())
  return (await response.json()) as AssistantResponse
}