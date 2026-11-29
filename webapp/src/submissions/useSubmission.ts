import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toast } from '@/toast'
import { useAuth } from '@/auth'
import { documentPath, forgetSubmission, submissionKeys, submissionsPath } from './submission-queries'
import type { SubmissionDetail, SubmissionDocument } from './submission-types'

/** One submission with its field values. The only API answer that carries values; kept in memory only. */
export function useSubmission(submissionId: string) {
  const { api } = useAuth()

  return useQuery({
    queryKey: submissionKeys.detail(submissionId),
    queryFn: () => api.request<SubmissionDetail>(submissionsPath(submissionId)),
    // A deleted submission stays deleted; retrying a 404 only delays the message.
    retry: false,
  })
}

/** The filled PDF as a Blob, downloaded with the clerk's token. Dropped from memory as soon as it is closed. */
export function useSubmissionDocument(submissionId: string, templateId: string) {
  const { api } = useAuth()

  return useQuery({
    queryKey: submissionKeys.document(submissionId, templateId),
    queryFn: () => api.requestBlob(documentPath(submissionId, templateId)),
    gcTime: 0,
    staleTime: Infinity,
    retry: false,
  })
}

export function useRetryDocument(submissionId: string) {
  const { api } = useAuth()
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (templateId: string) =>
      api.request<SubmissionDocument>(`${documentPath(submissionId, templateId)}/retry`, { method: 'POST' }),
    onSuccess: (document) => {
      queryClient.setQueryData<SubmissionDetail>(submissionKeys.detail(submissionId), (current) =>
        current
          ? {
              ...current,
              documents: current.documents.map((item) => (item.template_id === document.template_id ? document : item)),
            }
          : current,
      )
      queryClient.removeQueries({ queryKey: submissionKeys.document(submissionId, document.template_id) })
      if (document.status === 'ready') toast.success('Dokument je napravljen')
      else toast.error('Dokument ni ovog puta nije napravljen', { description: 'Pokušaj ponovo ili popuni obrazac ručno.' })
    },
  })
}

type FinishKind = 'printed' | 'dismissed'

/** "Odštampano" or dismissal: the server deletes everything, and so does the browser. */
export function useFinishSubmission(submissionId: string, { onFinished }: { onFinished: () => void }) {
  const { api } = useAuth()
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (kind: FinishKind) =>
      kind === 'printed'
        ? api.request<void>(`${submissionsPath(submissionId)}/printed`, { method: 'POST' })
        : api.request<void>(submissionsPath(submissionId), { method: 'DELETE' }),
    onSuccess: (_result, kind) => {
      forgetSubmission(queryClient, submissionId)
      toast.success(kind === 'printed' ? 'Podnesak je završen' : 'Podnesak je odbačen', {
        description: 'Podaci stranke su obrisani sa servera i iz pregledača.',
      })
      onFinished()
    },
  })
}
