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
  const queryClient = createQueryClient()
  render(
    <QueryClientProvider client={queryClient}>
      <AuthProvider fetchFn={fetchFn}>
        <RealtimeProvider createConnection={createConnection}>
          <RouterProvider router={router} />
        </RealtimeProvider>
      </AuthProvider>
    </QueryClientProvider>,
  )
  return { router, queryClient }
}

export function jsonResponse(body: unknown, status = 200) {
  const contentType = status >= 400 ? 'application/problem+json' : 'application/json'
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': contentType } })
}

export function problemResponse({ status, code, title = 'Greška' }: { status: number; code: string; title?: string }) {
  return jsonResponse({ title, status, code }, status)
}

type FakeRoute = (init: RequestInit | undefined) => Response | Promise<Response>

const defaultRoutes: Record<string, FakeRoute> = {
  'GET /api/submissions': () => jsonResponse({ submissions: [] }),
}

/**
 * A fake API keyed by "METHOD /path". An empty submission list is served by default; anything else not listed
 * answers 599 with the request in the title, so a missing fake shows up in the failing test's output.
 */
export function fakeApi(routes: Record<string, FakeRoute>): FetchFn {
  const allRoutes = { ...defaultRoutes, ...routes }
  return async (path, init) => {
    const key = `${init?.method ?? 'GET'} ${path}`
    const respond = allRoutes[key]
    if (!respond) return jsonResponse({ title: `no fake for ${key}`, status: 599 }, 599)
    return respond(init)
  }
}
