import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toast } from '@/toast'
import { useAuth } from '@/auth'
import type { Mapping, Template, TemplateSummary } from './template-types'

export const templateKeys = {
  list: ['templates'] as const,
  detail: (templateId: string) => ['templates', templateId] as const,
  file: (templateId: string) => ['templates', templateId, 'file'] as const,
}

// Processes show template names and field counts, so template changes refresh them too.
const processesKey = ['processes'] as const

function templatePath(templateId: string) {
  return `/api/templates/${encodeURIComponent(templateId)}`
}

export function useTemplates() {
  const { api } = useAuth()
  return useQuery({
    queryKey: templateKeys.list,
    queryFn: async () => (await api.request<{ templates: TemplateSummary[] }>('/api/templates')).templates,
  })
}

export function useTemplate(templateId: string) {
  const { api } = useAuth()
  return useQuery({
    queryKey: templateKeys.detail(templateId),
    queryFn: () => api.request<Template>(templatePath(templateId)),
    retry: false,
  })
}

export function useTemplateFile(templateId: string) {
  const { api } = useAuth()
  return useQuery({
    queryKey: templateKeys.file(templateId),
    queryFn: () => api.requestBlob(`${templatePath(templateId)}/file`),
    staleTime: Infinity,
    gcTime: 0,
    retry: false,
  })
}

export function useUploadTemplate() {
  const { api } = useAuth()
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ file, name }: { file: File; name: string }) => {
      const body = new FormData()
      body.append('file', file)
      if (name.trim()) body.append('name', name.trim())
      return api.request<Template>('/api/templates', { method: 'POST', body })
    },
    onSuccess: (template) => {
      queryClient.setQueryData(templateKeys.detail(template.id), template)
      void queryClient.invalidateQueries({ queryKey: templateKeys.list, exact: true })
      toast.success('Obrazac je otpremljen', { description: `„${template.name}“: proveri predlog mapiranja i potvrdi ga.` })
    },
  })
}

export function useSaveTemplate(templateId: string) {
  const { api } = useAuth()
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ name, mapping }: { name: string; mapping: Mapping }) =>
      api.request<Template>(templatePath(templateId), { method: 'PUT', body: JSON.stringify({ name, mapping }) }),
    onSuccess: (template) => {
      queryClient.setQueryData(templateKeys.detail(templateId), template)
      void queryClient.invalidateQueries({ queryKey: templateKeys.list, exact: true })
      void queryClient.invalidateQueries({ queryKey: processesKey })
    },
  })
}

export function useReanalyzeTemplate(templateId: string) {
  const { api } = useAuth()
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: () => api.request<Template>(`${templatePath(templateId)}/reanalyze`, { method: 'POST' }),
    onSuccess: (template) => {
      queryClient.setQueryData(templateKeys.detail(templateId), template)
      void queryClient.invalidateQueries({ queryKey: templateKeys.list, exact: true })
      toast.info('Obrazac je ponovo analiziran', { description: 'Predlog mapiranja je zamenjen; obrazac treba ponovo potvrditi.' })
    },
  })
}

export function useDeleteTemplate() {
  const { api } = useAuth()
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (templateId: string) => api.request<void>(templatePath(templateId), { method: 'DELETE' }),
    onSuccess: (_result, templateId) => {
      queryClient.removeQueries({ queryKey: templateKeys.detail(templateId) })
      void queryClient.invalidateQueries({ queryKey: templateKeys.list, exact: true })
      void queryClient.invalidateQueries({ queryKey: processesKey })
      toast.success('Obrazac je obrisan')
    },
  })
}
