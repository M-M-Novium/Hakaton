import { useQueryClient } from '@tanstack/react-query'
import { useCallback, useEffect, useState } from 'react'
import { Navigate, useNavigate, useParams } from 'react-router'
import { ApiError } from '@/api/api-client'
import { describeError } from '@/api/describe-error'
import { errorMessages } from '@/api/error-messages'
import { formatTime } from '@/format/format-date'
import { useDeskEvent } from '@/realtime'
import {
  DocumentViewer,
  FinishSubmission,
  SubmissionDocuments,
  SubmissionProblems,
  SubmissionValues,
  forgetSubmission,
  useFinishSubmission,
  useRetryDocument,
  useSubmission,
  type SubmissionDetail,
} from '@/submissions'

const finishedElsewhereNotice = 'Podnesak je završen u drugoj kartici ili mu je istekao rok, pa više nije dostupan.'

export function SubmissionPage() {
  const { submissionId } = useParams()
  if (!submissionId) return <Navigate to="/" replace />
  // A different submission is a different page: reset document selection and confirmations.
  return <SubmissionView key={submissionId} submissionId={submissionId} />
}

function SubmissionView({ submissionId }: { submissionId: string }) {
  const submission = useSubmission(submissionId)
  const backToList = useBackToList(submissionId)

  useDeskEvent('SubmissionRemoved', (event) => {
    if (event.submission_id === submissionId) backToList(finishedElsewhereNotice)
  })

  const isGone = submission.error instanceof ApiError && submission.error.code === 'submission_not_found'
  useEffect(() => {
    if (isGone) backToList(errorMessages.submission_not_found)
  }, [isGone, backToList])

  if (submission.isPending) return <p className="text-muted-foreground">Učitavanje podneska…</p>
  if (submission.isError) {
    return (
      <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
        {describeError(submission.error)}
      </p>
    )
  }
  return <SubmissionContent submission={submission.data} onFinished={() => backToList(undefined)} />
}

function SubmissionContent({ submission, onFinished }: { submission: SubmissionDetail; onFinished: () => void }) {
  const isReceived = submission.status === 'received'
  const firstReady = submission.documents.find((document) => document.status === 'ready')
  const [selectedTemplateId, setSelectedTemplateId] = useState(firstReady?.template_id)
  const retry = useRetryDocument(submission.submission_id)
  const finish = useFinishSubmission(submission.submission_id, { onFinished })
  const selected = submission.documents.find(
    (document) => document.template_id === selectedTemplateId && document.status === 'ready',
  )

  return (
    <article aria-labelledby="submission-title" className="flex flex-col gap-6">
      <header className="flex flex-col gap-1">
        <h2 id="submission-title" className="text-2xl font-semibold">{submission.process.name}</h2>
        <p className="text-sm text-muted-foreground">
          Primljeno u {formatTime(submission.received_at)} · podaci se brišu najkasnije{' '}
          {new Date(submission.delete_after).toLocaleString('sr-Latn-RS')}
        </p>
      </header>

      {isReceived ? (
        <>
          <section aria-labelledby="values-title" className="flex flex-col gap-3 rounded-xl border border-border bg-card p-5">
            <h3 id="values-title" className="text-lg font-semibold">Podaci stranke</h3>
            <SubmissionValues values={submission.values} />
          </section>

          <section aria-labelledby="documents-title" className="flex flex-col gap-3 rounded-xl border border-border bg-card p-5">
            <h3 id="documents-title" className="text-lg font-semibold">Dokumenti</h3>
            <SubmissionDocuments
              documents={submission.documents}
              selectedTemplateId={selected?.template_id}
              onSelect={setSelectedTemplateId}
              onRetry={(templateId) => retry.mutate(templateId)}
              retryingTemplateId={retry.isPending ? retry.variables : undefined}
              retryError={retry.error}
            />
            {selected && (
              <DocumentViewer
                submissionId={submission.submission_id}
                templateId={selected.template_id}
                name={selected.name}
              />
            )}
          </section>
        </>
      ) : (
        <SubmissionProblems problems={submission.problems} />
      )}

      <FinishSubmission
        canPrint={isReceived}
        onConfirm={(kind) => finish.mutate(kind)}
        isPending={finish.isPending}
        error={finish.error}
      />
    </article>
  )
}

/** Leaves the submission page and drops its data from memory; `notice` explains why, on the list side. */
function useBackToList(submissionId: string) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()

  // Stable reference: it is a dependency of the not-found effect above.
  return useCallback(
    (notice: string | undefined) => {
      forgetSubmission(queryClient, submissionId)
      void navigate('/', { replace: true, state: notice ? { notice } : undefined })
    },
    [navigate, queryClient, submissionId],
  )
}
