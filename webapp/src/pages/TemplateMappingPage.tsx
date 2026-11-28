import { Link, Navigate, useParams } from 'react-router'
import { describeError } from '@/api/describe-error'
import { useCatalog } from '@/catalog'
import { PdfFrame } from '@/foundation/PdfFrame'
import {
  MappingEditor,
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
    <main className="flex flex-col gap-6">
      <header className="flex flex-col gap-1">
        <BackLink />
        <h1 className="text-2xl font-semibold">{template.data.name}</h1>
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

      <div className="grid grid-cols-1 gap-6 xl:grid-cols-2">
        <section aria-label="Prazan obrazac">
          {file.data && <PdfFrame blob={file.data} title={`Obrazac ${template.data.name}`} />}
          {file.isPending && <p className="text-sm text-muted-foreground">Učitavanje PDF-a…</p>}
          {file.isError && <p className="text-sm text-muted-foreground">PDF nije moguće prikazati: {describeError(file.error)}</p>}
        </section>
        <MappingEditor
          // A new analysis or a saved version replaces the working copy.
          key={`${template.data.updated_at}-${template.data.analyzer_version}`}
          template={template.data}
          catalog={catalog.data}
          onConfirm={(change) => save.mutate(change)}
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
