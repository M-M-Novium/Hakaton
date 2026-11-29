// Shapes from contracts/staff-api.md ("Podnesci"). The list item is the same shape as the SubmissionReceived event.
import type { SubmissionSummary } from '@/realtime'

export type { SubmissionSummary }

export type SubmissionList = { submissions: SubmissionSummary[] }

export type SubmissionValue = {
  key: string
  label: string
  type: string
  value: unknown
  display_value?: string
}

export type ProblemReason = 'not_requested' | 'required' | 'type' | 'format' | 'option'

export type SubmissionProblem = { key: string; label: string; reason: ProblemReason }

export type SubmissionDocument = {
  template_id: string
  name: string
  status: 'ready' | 'failed'
  error_code?: string
}

export type SubmissionDetail = {
  submission_id: string
  status: 'received' | 'rejected'
  process: { id: string; name: string }
  received_at: string
  delete_after: string
  values: SubmissionValue[]
  problems: SubmissionProblem[]
  documents: SubmissionDocument[]
}
