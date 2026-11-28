import { QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { RouterProvider, createMemoryRouter } from 'react-router'
import type { FetchFn } from '@/api/api-client'
import { createQueryClient } from '@/app/query-client'
import { routes } from '@/app/router'
import { AuthProvider } from '@/auth'

/** Renders the real route tree at `path`, with the network replaced by `fetchFn`. */
export function renderApp({ path, fetchFn }: { path: string; fetchFn: FetchFn }) {
  const router = createMemoryRouter(routes, { initialEntries: [path] })
  render(
    <QueryClientProvider client={createQueryClient()}>
      <AuthProvider fetchFn={fetchFn}>
        <RouterProvider router={router} />
      </AuthProvider>
    </QueryClientProvider>,
  )
  return { router }
}

export function jsonResponse(body: unknown, status = 200) {
  const contentType = status >= 400 ? 'application/problem+json' : 'application/json'
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': contentType } })
}
