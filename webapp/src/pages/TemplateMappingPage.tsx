import { Link, Navigate, useParams } from 'react-router'
import { describeError } from '@/api/describe-error'
import { useCatalog } from '@/catalog'
import { TemplatePdfPreview } from '@/templates/TemplatePdfPreview'
import { focusElement, scrollToTop, toast } from '@/toast'
import {
  MappingEditor,
  mappingErrorsOf,
  mappingFieldElementId,
  TemplateStatus,
  useReanalyzeTemplate,
  useSaveTemplate,
  useTemplate,
  useTemplateFile,
} from '@/templates'

export function TemplateMappingPage() {
  const { templateId } = useParams()
  if (!templateId) return <Navigate to="/obrasci" replace />
  return <TemplateMapping key={templateId} templateId={templateId} />
}

function TemplateMapping({ templateId }: { templateId: string }) {
  const template = useTemplate(templateId)
  const catalog = useCatalog()
  const file = useTemplateFile(templateId)
  const save = useSaveTemplate(templateId)
  const reanalyze = useReanalyzeTemplate(templateId)

  const loadError = template.error ?? catalog.error
  if (loadError) {
    return (
      <main className="flex flex-col gap-3">
        <BackLink />
        <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">{describeError(loadError)}</p>
      </main>
    )
  }
  if (!template.data || !catalog.data) return <p className="text-muted-foreground">Učitavanje obrasca…</p>

  return (
    <main className="grid gap-4">
      <header className="grid gap-2 rounded-2xl border border-accent-border bg-accent-surface p-5 sm:p-7">
        <BackLink />
        <h1 className="break-words text-3xl font-bold tracking-tight sm:text-4xl">{template.data.name}</h1>
        <p className="flex flex-wrap gap-3 text-sm text-muted-foreground">
          <TemplateStatus status={template.data.status} />
          <span>Analizator: {template.data.analyzer_version}</span>
        </p>
        {save.isSuccess && (
          <p role="status" className="rounded-md bg-success/15 px-3 py-2 text-sm font-medium text-success">
            Mapiranje je potvrđeno. Obrazac može da se doda u proces.
          </p>
        )}
      </header>

      <div className="grid min-w-0 grid-cols-1 items-start gap-4 xl:grid-cols-2">
        <section aria-label="Prazan obrazac" className="grid min-w-0 gap-3 rounded-2xl border border-border bg-card p-4 sm:p-5">
          <h2 className="text-xl font-semibold tracking-tight">Pregled PDF-a</h2>
          {file.data && <TemplatePdfPreview blob={file.data} title={`Obrazac ${template.data.name}`} fields={template.data.mapping.fields} />}
          {file.isPending && <p className="text-sm text-muted-foreground">Učitavanje PDF-a…</p>}
          {file.isError && <p className="text-sm text-muted-foreground">PDF nije moguće prikazati: {describeError(file.error)}</p>}
        </section>
        <MappingEditor
          // A new analysis or a saved version replaces the working copy.
          key={`${template.data.updated_at}-${template.data.analyzer_version}`}
          template={template.data}
          catalog={catalog.data}
          onConfirm={(change) =>
            save.mutate(change, {
              onSuccess: (saved) => {
                // The result is shown in the page header, so the clerk is taken back to the top.
                scrollToTop()
                toast.success('Mapiranje je sačuvano', { description: `„${saved.name}“ je spreman za procese.` })
              },
              onError: (error) => {
                const fieldErrors = mappingErrorsOf(error)
                const first = fieldErrors[0]
                if (!first) {
                  toast.error('Mapiranje nije sačuvano', { description: describeError(error) })
                  return
                }
                toast.error(`Neispravnih polja: ${fieldErrors.length}`, {
                  description: 'Mapiranje nije sačuvano. Ispravi označena polja.',
                  action: { label: 'Idi na prvo polje', onClick: () => focusElement(mappingFieldElementId(first.field_id)) },
                })
              },
            })
          }
          isSaving={save.isPending}
          saveError={save.error}
          onReanalyze={() => {
            save.reset()
            reanalyze.mutate()
          }}
          isReanalyzing={reanalyze.isPending}
          reanalyzeError={reanalyze.error}
        />
      </div>
    </main>
  )
}

function BackLink() {
  return (
    <Link to="/obrasci" className="text-sm text-primary hover:underline">
      ← Svi obrasci
    </Link>
  )
}
