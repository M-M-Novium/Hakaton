import { useEffect, useRef, useState } from 'react'

type PdfFrameProps = {
  blob: Blob
  title: string
  /** When set, a button with this label prints the frame's document. */
  printLabel?: string
}

/** Shows a PDF Blob in a frame. The object URL lives exactly as long as the frame, then leaves memory. */
export function PdfFrame({ blob, title, printLabel }: PdfFrameProps) {
  const frameRef = useRef<HTMLIFrameElement>(null)
  const [isLoaded, setIsLoaded] = useState(false)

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
      {printLabel && (
        <div>
          <button
            type="button"
            onClick={handlePrint}
            disabled={!isLoaded}
            className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:bg-primary/90 disabled:opacity-60"
          >
            {printLabel}
          </button>
        </div>
      )}
      <iframe
        ref={frameRef}
        title={title}
        onLoad={() => setIsLoaded(true)}
        className="h-[70vh] w-full rounded-lg border border-border bg-muted"
      />
    </div>
  )
}
