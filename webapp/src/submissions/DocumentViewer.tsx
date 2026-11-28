import { useEffect, useRef, useState } from 'react'
import { describeError } from '@/api/describe-error'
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
  return <PdfFrame key={templateId} blob={document.data} title={name} />
}

function PdfFrame({ blob, title }: { blob: Blob; title: string }) {
  const frameRef = useRef<HTMLIFrameElement>(null)
  const [isLoaded, setIsLoaded] = useState(false)

  // The object URL is created and revoked with the frame, so the PDF leaves memory when it is closed.
  useEffect(() => {
    const frame = frameRef.current
    if (!frame) return
    const url = URL.createObjectURL(blob)
    frame.src = url
    return () => URL.revokeObjectURL(url)
  }, [blob])

  function handlePrint() {
    const frameWindow = frameRef.current?.contentWindow
    if (!frameWindow) return
    frameWindow.focus()
    frameWindow.print()
  }

  return (
    <div className="flex flex-col gap-2">
      <div>
        <button
          type="button"
          onClick={handlePrint}
          disabled={!isLoaded}
          className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:bg-primary/90 disabled:opacity-60"
        >
          Štampaj dokument
        </button>
      </div>
      <iframe
        ref={frameRef}
        title={title}
        onLoad={() => setIsLoaded(true)}
        className="h-[70vh] w-full rounded-lg border border-border bg-muted"
      />
    </div>
  )
}
