import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useEffectEvent, useState, type ReactNode } from 'react'
import { createApiClient, type FetchFn } from '@/api/api-client'
import { AuthContext } from './auth-context'
import type { Credentials, LoginResponse, Session } from './auth-types'
import { clearSession, readSession, writeSession } from './session-storage'

// setTimeout cannot wait longer than ~24.8 days; tokens are far shorter, this only guards overflow.
const maxTimerDelayMs = 2_147_483_647

type AuthProviderProps = {
  children: ReactNode
  fetchFn?: FetchFn
}

export function AuthProvider({ children, fetchFn = defaultFetch }: AuthProviderProps) {
  const queryClient = useQueryClient()
  const [initialSession] = useState(() => readSession())
  const [session, setSession] = useState(initialSession)
  // The API client is created once and reads the token at call time; the token only changes in login/logout.
  const [connection] = useState(() => createConnection({ fetchFn, initialToken: initialSession?.accessToken }))

  function logout() {
    connection.setToken(undefined)
    clearSession()
    // Submission values must not outlive the clerk's session (contracts/staff-api.md).
    queryClient.clear()
    setSession(undefined)
  }

  async function login(credentials: Credentials) {
    const response = await connection.api.request<LoginResponse>('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify(credentials),
    })
    const nextSession: Session = {
      accessToken: response.access_token,
      expiresAt: response.expires_at,
      user: response.user,
    }
    connection.setToken(nextSession.accessToken)
    writeSession(nextSession)
    setSession(nextSession)
  }

  useEffect(() => {
    connection.setUnauthorizedHandler(logout)
  })

  const handleExpired = useEffectEvent(logout)
  useEffect(() => {
    if (!session) return
    const delayMs = Math.min(Date.parse(session.expiresAt) - Date.now(), maxTimerDelayMs)
    const timer = setTimeout(handleExpired, Math.max(delayMs, 0))
    return () => clearTimeout(timer)
  }, [session])

  return <AuthContext value={{ session, api: connection.api, login, logout }}>{children}</AuthContext>
}

/** Holds the current token and the 401 handler outside React state, next to the client that uses them. */
function createConnection({ fetchFn, initialToken }: { fetchFn: FetchFn; initialToken: string | undefined }) {
  let token = initialToken
  let handleUnauthorized = () => {}

  const api = createApiClient({
    fetchFn,
    getToken: () => token,
    onUnauthorized: () => handleUnauthorized(),
  })

  return {
    api,
    setToken(next: string | undefined) {
      token = next
    },
    setUnauthorizedHandler(handler: () => void) {
      handleUnauthorized = handler
    },
  }
}

function defaultFetch(input: string, init?: RequestInit) {
  return fetch(input, init)
}
