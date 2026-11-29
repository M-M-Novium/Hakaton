import { Link, useNavigate, useParams } from 'react-router'
import { describeError } from '@/api/describe-error'
import { ProcessForm, useProcess, useSaveProcess, type ProcessDetail } from '@/processes'
import { useTemplates } from '@/templates'

/** /procesi/novi creates a process; /procesi/:processId/izmena edits one. */
export function ProcessFormPage() {
  const { processId } = useParams()
  return processId ? <EditProcess key={processId} processId={processId} /> : <ProcessEditor process={undefined} />
}

function EditProcess({ processId }: { processId: string }) {
  const process = useProcess(processId)
  if (process.isError) {
    return <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">{describeError(process.error)}</p>
  }
  if (!process.data) return <p className="text-muted-foreground">Učitavanje procesa…</p>
  return <ProcessEditor process={process.data} />
}

function ProcessEditor({ process }: { process: ProcessDetail | undefined }) {
  const navigate = useNavigate()
  const templates = useTemplates()
  const save = useSaveProcess(process?.id)

  return (
    <main className="grid gap-4">
      <header className="grid gap-2 rounded-2xl border border-accent-border bg-accent-surface p-5 sm:p-7">
        <Link to={process ? `/procesi/${process.id}` : '/procesi'} className="text-sm text-primary hover:underline">
          ← Nazad
        </Link>
        <h1 className="break-words text-3xl font-bold tracking-tight sm:text-4xl">{process ? `Izmena procesa: ${process.name}` : 'Nov proces'}</h1>
      </header>
      {templates.isError && (
        <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">{describeError(templates.error)}</p>
      )}
      {templates.isPending && <p className="text-sm text-muted-foreground">Učitavanje obrazaca…</p>}
      {templates.data && (
        <ProcessForm
          initialName={process?.name ?? ''}
          initialTemplateIds={process?.templates.map((template) => template.id) ?? []}
          templates={templates.data}
          onSave={(input) => save.mutate(input, { onSuccess: (saved) => void navigate(`/procesi/${saved.id}`) })}
          isSaving={save.isPending}
          error={save.error}
        />
      )}
    </main>
  )
}
