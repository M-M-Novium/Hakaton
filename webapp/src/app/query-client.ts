import { QueryClient } from '@tanstack/react-query'

const staleTimeMs = 30_000

export function createQueryClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: staleTimeMs,
        retry: 1,
      },
    },
  })
}
