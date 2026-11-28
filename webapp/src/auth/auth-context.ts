import { createContext } from 'react'
import type { ApiClient } from '@/api/api-client'
import type { Credentials, Session } from './auth-types'

export type AuthContextValue = {
  session: Session | undefined
  api: ApiClient
  login: (credentials: Credentials) => Promise<void>
  logout: () => void
}

export const AuthContext = createContext<AuthContextValue | undefined>(undefined)
