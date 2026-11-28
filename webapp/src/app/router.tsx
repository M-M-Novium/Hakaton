import { Navigate, createBrowserRouter, type RouteObject } from 'react-router'
import { RequireAuth, loginPath } from '@/auth'
import { AppLayout } from '@/pages/AppLayout'
import { DeskPage } from '@/pages/DeskPage'
import { LoginPage } from '@/pages/LoginPage'

export const routes: RouteObject[] = [
  { path: loginPath, element: <LoginPage /> },
  {
    element: <RequireAuth />,
    children: [
      {
        element: <AppLayout />,
        children: [{ index: true, element: <DeskPage /> }],
      },
    ],
  },
  { path: '*', element: <Navigate to="/" replace /> },
]

export function createAppRouter() {
  return createBrowserRouter(routes)
}
