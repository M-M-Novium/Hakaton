import type { Session } from './auth-types'

// sessionStorage: the token disappears when the desk tab is closed (design.md, decision 7).
const storageKey = 'tapni.session'

export function readSession(now: Date = new Date()): Session | undefined {
  const raw = safeGet()
  if (!raw) return undefined

  const session = parseSession(raw)
  if (!session || isExpired(session, now)) {
    clearSession()
    return undefined
  }
  return session
}

export function writeSession(session: Session) {
  try {
    sessionStorage.setItem(storageKey, JSON.stringify(session))
  } catch {
    // Storage can be blocked (private mode); the session then lives only in memory until reload.
  }
}

export function clearSession() {
  try {
    sessionStorage.removeItem(storageKey)
  } catch {
    // Nothing stored if storage is blocked.
  }
}

export function isExpired({ expiresAt }: Pick<Session, 'expiresAt'>, now: Date = new Date()) {
  return Date.parse(expiresAt) <= now.getTime()
}

function safeGet() {
  try {
    return sessionStorage.getItem(storageKey)
  } catch {
    return null
  }
}

function parseSession(raw: string): Session | undefined {
  try {
    const value: unknown = JSON.parse(raw)
    return isSession(value) ? value : undefined
  } catch {
    return undefined
  }
}

function isSession(value: unknown): value is Session {
  if (typeof value !== 'object' || value === null) return false
  const candidate: Record<string, unknown> = { ...value }
  return (
    typeof candidate.accessToken === 'string' &&
    typeof candidate.expiresAt === 'string' &&
    typeof candidate.user === 'object' &&
    candidate.user !== null
  )
}
