import type { QueryClient } from '@tanstack/react-query'
import type { SubmissionList, SubmissionSummary } from './submission-types'

export const submissionKeys = {
  list: ['submissions'] as const,
  detail: (submissionId: string) => ['submission', submissionId] as const,
  document: (submissionId: string, templateId: string) => ['submission', submissionId, 'document', templateId] as const,
}

export function submissionsPath(submissionId: string) {
  return `/api/submissions/${encodeURIComponent(submissionId)}`
}

export function documentPath(submissionId: string, templateId: string) {
  return `${submissionsPath(submissionId)}/documents/${encodeURIComponent(templateId)}`
}

/** Adds a submission to the cached list right away (oldest first, no duplicates). */
export function addToList(queryClient: QueryClient, item: SubmissionSummary) {
  queryClient.setQueryData<SubmissionList>(submissionKeys.list, (current) => {
    if (!current) return current
    const others = current.submissions.filter((existing) => existing.submission_id !== item.submission_id)
    const submissions = [...others, item].toSorted((a, b) => a.received_at.localeCompare(b.received_at))
    return { submissions }
  })
}

/**
 * Forgets a finished submission everywhere in memory: list entry, detail with field values, and documents
 * (spec clerk-workspace: client data must not stay in the browser).
 */
export function forgetSubmission(queryClient: QueryClient, submissionId: string) {
  queryClient.setQueryData<SubmissionList>(submissionKeys.list, (current) =>
    current
      ? { submissions: current.submissions.filter((item) => item.submission_id !== submissionId) }
      : current,
  )
  queryClient.removeQueries({ queryKey: submissionKeys.detail(submissionId) })
}
