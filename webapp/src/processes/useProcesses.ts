import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toast } from '@/toast'
import { ApiError } from '@/api/api-client'
import { useAuth } from '@/auth'
import type { ProcessDetail, ProcessInput, ProcessSummary } from './process-types'

export const processKeys = {
  list: ['processes'] as const,
  detail: (processId: string) => ['processes', processId] as const,
}

// Template lists show in how many processes a template is.
const templatesListKey = ['templates'] as const

function processPath(processId: string) {
  return `/api/processes/${encodeURIComponent(processId)}`
}

export function useProcesses() {
  const { api } = useAuth()
  return useQuery({
    queryKey: processKeys.list,
    queryFn: async () => (await api.request<{ processes: ProcessSummary[] }>('/api/processes')).processes,
  })
}

export function useProcess(processId: string) {
  const { api } = useAuth()
  return useQuery({
    queryKey: processKeys.detail(processId),
    queryFn: () => api.request<ProcessDetail>(processPath(processId)),
    retry: false,
  })
}

/** Creates a process, or updates it when `processId` is given. */
export function useSaveProcess(processId: string | undefined) {
  const { api } = useAuth()
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (input: ProcessInput) =>
      processId
        ? api.request<ProcessDetail>(processPath(processId), { method: 'PUT', body: JSON.stringify(input) })
        : api.request<ProcessDetail>('/api/processes', { method: 'POST', body: JSON.stringify(input) }),
    onSuccess: (process) => {
      queryClient.setQueryData(processKeys.detail(process.id), process)
      void queryClient.invalidateQueries({ queryKey: processKeys.list, exact: true })
      void queryClient.invalidateQueries({ queryKey: templatesListKey, exact: true })
      toast.success(processId ? 'Izmene procesa su sačuvane' : 'Proces je napravljen', { description: `„${process.name}“` })
    },
  })
}

export function useDeleteProcess() {
  const { api } = useAuth()
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (processId: string) => api.request<void>(processPath(processId), { method: 'DELETE' }),
    onSuccess: (_result, processId) => {
      queryClient.removeQueries({ queryKey: processKeys.detail(processId) })
      void queryClient.invalidateQueries({ queryKey: processKeys.list, exact: true })
      void queryClient.invalidateQueries({ queryKey: templatesListKey, exact: true })
      toast.success('Proces je obrisan', { description: 'Obrasci procesa su ostali sačuvani.' })
    },
  })
}

/** `keys` from a 409 field_conflict: profile keys asked with different types by the chosen templates. */
export function conflictingKeys(error: Error | null): string[] {
  if (!(error instanceof ApiError) || error.code !== 'field_conflict') return []
  const { keys } = error.problem
  return Array.isArray(keys) ? keys.filter((key): key is string => typeof key === 'string') : []
}
