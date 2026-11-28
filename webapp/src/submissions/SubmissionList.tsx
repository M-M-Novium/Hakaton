import { NavLink } from 'react-router'
import { formatTime } from '@/format/format-date'
import type { SubmissionSummary } from './submission-types'

type SubmissionListProps = {
  submissions: SubmissionSummary[]
  newIds: ReadonlySet<string>
  onOpen: (submissionId: string) => void
}

export function SubmissionList({ submissions, newIds, onOpen }: SubmissionListProps) {
  if (submissions.length === 0) {
    return (
      <p className="rounded-lg border border-dashed border-border px-4 py-6 text-center text-sm text-muted-foreground">
        Čeka se stranka. Podnesak se pojavljuje ovde čim stranka prisloni telefon na terminal.
      </p>
    )
  }

  return (
    <ul aria-label="Podnesci na čekanju" className="flex flex-col gap-2">
      {submissions.map((item) => (
        <li key={item.submission_id}>
          <NavLink
            to={`/podnesci/${item.submission_id}`}
            onClick={() => onOpen(item.submission_id)}
            className={({ isActive }) =>
              `flex flex-col gap-1 rounded-lg border px-4 py-3 hover:bg-muted ${
                isActive ? 'border-primary bg-primary/5' : 'border-border bg-card'
              }`
            }
          >
            <span className="flex items-center justify-between gap-2">
              <span className="font-medium">{item.process.name}</span>
              {newIds.has(item.submission_id) && (
                <span className="rounded-full bg-primary px-2 py-0.5 text-xs font-semibold text-primary-foreground">Novo</span>
              )}
            </span>
            <span className="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-muted-foreground">
              <span>Primljeno u {formatTime(item.received_at)}</span>
              <SubmissionStatus submission={item} />
            </span>
          </NavLink>
        </li>
      ))}
    </ul>
  )
}

function SubmissionStatus({ submission }: { submission: SubmissionSummary }) {
  if (submission.status === 'rejected') {
    return <span className="font-medium text-destructive">Odbijen – sporna polja</span>
  }
  if (submission.failed_document_count > 0) {
    return (
      <span className="font-medium text-warning">
        {submission.failed_document_count} od {submission.document_count} dok. nije napravljeno
      </span>
    )
  }
  return <span className="font-medium text-success">{formatDocumentCount(submission.document_count)}</span>
}

function formatDocumentCount(count: number) {
  if (count === 1) return '1 dokument spreman'
  return `${count} dokumenta spremna`
}
