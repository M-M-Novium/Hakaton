import { Navigate, createBrowserRouter, type RouteObject } from 'react-router'
import { RequireAuth, loginPath } from '@/auth'
import { AppLayout } from '@/pages/AppLayout'
import { DeskIdlePanel, DeskPage } from '@/pages/DeskPage'
import { LoginPage } from '@/pages/LoginPage'
import { ProcessesPage } from '@/pages/ProcessesPage'
import { RouteErrorPage } from '@/pages/RouteErrorPage'
import { SubmissionPage } from '@/pages/SubmissionPage'
import { SystemStatusPage } from '@/pages/SystemStatusPage'
import { TemplatesPage } from '@/pages/TemplatesPage'

export const routes: RouteObject[] = [
  {
    errorElement: <RouteErrorPage />,
    children: [
      { path: loginPath, element: <LoginPage /> },
      {
        element: <RequireAuth />,
        children: [
          {
            element: <AppLayout />,
            children: [
              {
                // Inside the layout, so a crashing page keeps the header (navigation, sign-out).
                errorElement: <RouteErrorPage />,
                children: [
                  {
                    element: <DeskPage />,
                    children: [
                      { index: true, element: <DeskIdlePanel /> },
                      { path: 'podnesci/:submissionId', element: <SubmissionPage /> },
                    ],
                  },
                  { path: 'obrasci', element: <TemplatesPage /> },
                  { path: 'procesi', element: <ProcessesPage /> },
                  { path: 'stanje', element: <SystemStatusPage /> },
                ],
              },
            ],
          },
        ],
      },
      { path: '*', element: <Navigate to="/" replace /> },
    ],
  },
]

export function createAppRouter() {
  return createBrowserRouter(routes)
}
