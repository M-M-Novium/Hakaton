import { describeError } from '@/api/describe-error'
import { documentErrorMessage } from './submission-messages'
import type { SubmissionDocument } from './submission-types'

type SubmissionDocumentsProps = {
  documents: SubmissionDocument[]
  selectedTemplateId: string | undefined
  onSelect: (templateId: string) => void
  onRetry: (templateId: string) => void
  retryingTemplateId: string | undefined
  retryError: Error | null
}

export function SubmissionDocuments({
  documents,
  selectedTemplateId,
  onSelect,
  onRetry,
  retryingTemplateId,
  retryError,
}: SubmissionDocumentsProps) {
  return (
    <ul aria-label="Dokumenti" className="flex flex-col gap-2">
      {documents.map((document) => {
        const isSelected = document.template_id === selectedTemplateId
        return (
          <li
            key={document.template_id}
            className={`flex flex-col gap-2 rounded-lg border px-4 py-3 ${isSelected ? 'border-primary bg-primary/5' : 'border-border'}`}
          >
            <span className="flex flex-wrap items-center justify-between gap-2">
              <span className="font-medium">{document.name}</span>
              {document.status === 'ready' ? (
                <button
                  type="button"
                  onClick={() => onSelect(document.template_id)}
                  aria-pressed={isSelected}
                  className="rounded-md border border-border px-3 py-1 text-sm font-medium hover:bg-muted"
                >
                  {isSelected ? 'Prikazan' : 'Prikaži'}
                </button>
              ) : (
                <span className="rounded-full bg-destructive/15 px-3 py-0.5 text-sm font-medium text-destructive">
                  Nije napravljen
                </span>
              )}
            </span>
            {document.status === 'failed' && (
              <span className="flex flex-col gap-2 text-sm">
                <span>{documentErrorMessage(document.error_code)}</span>
                <span>
                  <button
                    type="button"
                    onClick={() => onRetry(document.template_id)}
                    disabled={retryingTemplateId === document.template_id}
                    className="rounded-md border border-border px-3 py-1 font-medium hover:bg-muted disabled:opacity-60"
                  >
                    {retryingTemplateId === document.template_id ? 'Pravljenje…' : 'Pokušaj ponovo'}
                  </button>
                </span>
              </span>
            )}
          </li>
        )
      })}
      {retryError && (
        <li role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
          {describeError(retryError)}
        </li>
      )}
    </ul>
  )
}
