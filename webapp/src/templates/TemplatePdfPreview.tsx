import { useEffect, useRef, useState } from 'react'
import type { PDFDocumentProxy, RenderTask } from 'pdfjs-dist'
import { PdfFrame } from '@/foundation/PdfFrame'
import type { MappingField, PdfRect } from './template-types'

type Props = { blob: Blob; title: string; fields: MappingField[] }

export function TemplatePdfPreview({ blob, title, fields }: Props) {
  if (!fields.some((field) => 'page' in field.placement &&
    (field.placement.segments?.length || field.options?.some((option) => option.rect)))) {
    return <PdfFrame blob={blob} title={title} />
  }

  return <AnnotatedPdf blob={blob} title={title} fields={fields} />
}

function AnnotatedPdf({ blob, title, fields }: Props) {
  const canvas = useRef<HTMLCanvasElement>(null)
  const [pdf, setPdf] = useState<PDFDocumentProxy>()
  const [pageIndex, setPageIndex] = useState(0)
  const [size, setSize] = useState<{ width: number; height: number }>()
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    let active = true
    let dispose: (() => void) | undefined

    async function openDocument() {
      const [library, worker, data] = await Promise.all([
        import('pdfjs-dist'),
        import('pdfjs-dist/build/pdf.worker.min.mjs?url'),
        blob.arrayBuffer(),
      ])
      if (!active) return
      library.GlobalWorkerOptions.workerSrc = worker.default
      const task = library.getDocument({ data })
      dispose = () => { void task.destroy().catch(() => {}) }
      const document = await task.promise
      if (active) setPdf(document)
    }

    void openDocument().catch(() => { if (active) setFailed(true) })
    return () => {
      active = false
      dispose?.()
    }
  }, [blob])

  useEffect(() => {
    const target = canvas.current
    if (!pdf || !target) return
    let active = true
    let renderTask: RenderTask | undefined
    setSize(undefined)

    async function drawPage(document: PDFDocumentProxy, element: HTMLCanvasElement) {
      const page = await document.getPage(pageIndex + 1)
      if (!active) return
      // Mapping coordinates are measured from the top-left of the unrotated page.
      const units = page.getViewport({ scale: 1, rotation: 0 })
      const viewport = page.getViewport({ scale: 1.5, rotation: 0 })
      element.width = Math.ceil(viewport.width)
      element.height = Math.ceil(viewport.height)
      renderTask = page.render({ canvas: element, viewport })
      await renderTask.promise
      if (active) setSize({ width: units.width, height: units.height })
    }

    void drawPage(pdf, target).catch(() => { if (active) setFailed(true) })
    return () => {
      active = false
      renderTask?.cancel()
    }
  }, [pdf, pageIndex])

  if (failed) {
    return (
      <div className="grid gap-2">
        <p role="status" className="text-sm text-muted-foreground">PDF se prikazuje bez oznaka jer označeni pregled nije učitan.</p>
        <PdfFrame blob={blob} title={title} />
      </div>
    )
  }

  return (
    <div className="grid gap-3">
      {pdf && (
        <nav aria-label="Stranice PDF-a" className="flex flex-wrap items-center justify-between gap-2 text-sm">
          <button type="button" disabled={pageIndex === 0} onClick={() => setPageIndex(pageIndex - 1)} className="rounded-md border border-border px-3 py-1.5 hover:bg-muted disabled:opacity-50">Prethodna</button>
          <span aria-live="polite">Stranica {pageIndex + 1} od {pdf.numPages}</span>
          <button type="button" disabled={pageIndex + 1 === pdf.numPages} onClick={() => setPageIndex(pageIndex + 1)} className="rounded-md border border-border px-3 py-1.5 hover:bg-muted disabled:opacity-50">Sledeća</button>
        </nav>
      )}
      {!size && <p role="status" className="text-sm text-muted-foreground">Učitavanje stranice PDF-a…</p>}
      <div className="relative overflow-hidden rounded-lg border border-border bg-white" hidden={!size}>
        <canvas ref={canvas} role="img" aria-label={title} className="block h-auto w-full" />
        {size && fields.flatMap((field) => {
          if (!('page' in field.placement) || field.placement.page !== pageIndex) return []
          return [
            ...(field.placement.segments ?? []).map((rect, index) => (
              <PdfMarker key={`${field.id}-segment-${index}`} rect={rect} size={size} label={`${field.label} · deo ${index + 1}`} kind="segment" />
            )),
            ...(field.options ?? []).flatMap((option, index) => option.rect ? (
              <PdfMarker key={`${field.id}-option-${index}`} rect={option.rect} size={size} label={`${field.label} · ${option.label}`} kind="option" />
            ) : []),
          ]
        })}
      </div>
      <div className="flex flex-wrap gap-x-4 gap-y-1 text-sm text-muted-foreground">
        <span><span aria-hidden="true" className="mr-1 inline-block size-3 rounded-sm border border-emerald-700 bg-emerald-400/30" />Delovi polja</span>
        <span><span aria-hidden="true" className="mr-1 inline-block size-3 rounded-sm border border-violet-700 bg-violet-400/30" />Mesta opcija</span>
      </div>
    </div>
  )
}

function PdfMarker({ rect: [x0, y0, x1, y1], size, label, kind }: {
  rect: PdfRect
  size: { width: number; height: number }
  label: string
  kind: 'segment' | 'option'
}) {
  return (
    <span
      title={label}
      className={`absolute border ${kind === 'segment' ? 'border-emerald-700 bg-emerald-400/30' : 'border-violet-700 bg-violet-400/30'}`}
      style={{
        left: `${x0 / size.width * 100}%`,
        top: `${y0 / size.height * 100}%`,
        width: `${(x1 - x0) / size.width * 100}%`,
        height: `${(y1 - y0) / size.height * 100}%`,
      }}
    />
  )
}
