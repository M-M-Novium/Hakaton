import { Navigate, Outlet, useLocation } from 'react-router'
import { useAuth } from './useAuth'

export const loginPath = '/prijava'

/** Route guard: anonymous visitors go to the login page and come back after signing in. */
export function RequireAuth() {
  const { session } = useAuth()
  const location = useLocation()

  if (!session) {
    return <Navigate to={loginPath} replace state={{ from: location.pathname }} />
  }
  return <Outlet />
}
