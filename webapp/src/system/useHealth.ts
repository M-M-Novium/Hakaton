import { useQuery } from '@tanstack/react-query'
import { useAuth } from '@/auth'
import type { HealthReport } from './health-types'

const refreshIntervalMs = 10_000
// The API answers 503 with the same report when the database is down; that is data, not an error.
const databaseDownStatus = 503

export function useHealth() {
  const { api } = useAuth()

  return useQuery({
    queryKey: ['health'],
    queryFn: () => api.request<HealthReport>('/health', {}, { acceptStatuses: [databaseDownStatus] }),
    refetchInterval: refreshIntervalMs,
  })
}
