import { QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { RouterProvider, createMemoryRouter } from 'react-router'
import type { FetchFn } from '@/api/api-client'
import { createQueryClient } from '@/app/query-client'
import { routes } from '@/app/router'
import { AuthProvider } from '@/auth'
import { RealtimeProvider, type CreateDeskConnection } from '@/realtime'
import { createFakeDeskConnection } from './fake-desk-connection'

type RenderAppOptions = {
  path: string
  fetchFn: FetchFn
  createConnection?: CreateDeskConnection
}

/** Renders the real route tree at `path`, with the network and the live channel replaced by fakes. */
export function renderApp({ path, fetchFn, createConnection = createFakeDeskConnection().create }: RenderAppOptions) {
  const router = createMemoryRouter(routes, { initialEntries: [path] })
  render(
    <QueryClientProvider client={createQueryClient()}>
      <AuthProvider fetchFn={fetchFn}>
        <RealtimeProvider createConnection={createConnection}>
          <RouterProvider router={router} />
        </RealtimeProvider>
      </AuthProvider>
    </QueryClientProvider>,
  )
  return { router }
}

export function jsonResponse(body: unknown, status = 200) {
  const contentType = status >= 400 ? 'application/problem+json' : 'application/json'
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': contentType } })
}
