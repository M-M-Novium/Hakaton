import { describeError } from '@/api/describe-error'
import { PdfFrame } from '@/foundation/PdfFrame'
import { useSubmissionDocument } from './useSubmission'

type DocumentViewerProps = { submissionId: string; templateId: string; name: string }

/** Shows one filled PDF in a frame and prints that frame (design.md, decision 9). */
export function DocumentViewer({ submissionId, templateId, name }: DocumentViewerProps) {
  const document = useSubmissionDocument(submissionId, templateId)

  if (document.isPending) return <p className="text-sm text-muted-foreground">Učitavanje dokumenta…</p>
  if (document.isError) {
    return (
      <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
        {describeError(document.error)}
      </p>
    )
  }
  return <PdfFrame key={templateId} blob={document.data} title={name} printLabel="Štampaj dokument" />
}
