import { Navigate, createBrowserRouter, type RouteObject } from 'react-router'
import { RequireAuth, loginPath } from '@/auth'
import { AppLayout } from '@/pages/AppLayout'
import { DeskIdlePanel, DeskPage } from '@/pages/DeskPage'
import { LoginPage } from '@/pages/LoginPage'
import { ProcessDetailPage } from '@/pages/ProcessDetailPage'
import { ProcessFormPage } from '@/pages/ProcessFormPage'
import { ProcessQrPrintPage } from '@/pages/ProcessQrPrintPage'
import { ProcessesPage } from '@/pages/ProcessesPage'
import { RouteErrorPage } from '@/pages/RouteErrorPage'
import { SubmissionPage } from '@/pages/SubmissionPage'
import { SystemStatusPage } from '@/pages/SystemStatusPage'
import { TemplateMappingPage } from '@/pages/TemplateMappingPage'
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
                  { path: 'obrasci/:templateId', element: <TemplateMappingPage /> },
                  { path: 'procesi', element: <ProcessesPage /> },
                  { path: 'procesi/novi', element: <ProcessFormPage /> },
                  { path: 'procesi/:processId', element: <ProcessDetailPage /> },
                  { path: 'procesi/:processId/izmena', element: <ProcessFormPage /> },
                  { path: 'stanje', element: <SystemStatusPage /> },
                ],
              },
            ],
          },
          // Outside the app shell: a clean sheet with only the QR code, process and institution.
          { path: 'procesi/:processId/stampa', element: <ProcessQrPrintPage />, errorElement: <RouteErrorPage /> },
        ],
      },
      { path: '*', element: <Navigate to="/" replace /> },
    ],
  },
]

export function createAppRouter() {
  return createBrowserRouter(routes)
}
