import { useNavigate } from 'react-router'
import { describeError } from '@/api/describe-error'
import {
  TemplateList,
  UploadTemplateForm,
  processesUsingTemplate,
  useDeleteTemplate,
  useTemplates,
  useUploadTemplate,
} from '@/templates'

export function TemplatesPage() {
  const navigate = useNavigate()
  const templates = useTemplates()
  const upload = useUploadTemplate()
  const remove = useDeleteTemplate()
  const blockingProcesses = processesUsingTemplate(remove.error)

  function handleUpload(file: { file: File; name: string }) {
    upload.mutate(file, { onSuccess: (template) => void navigate(`/obrasci/${template.id}`) })
  }

  return (
    <main className="grid gap-4">
      <header className="workspace-banner">
        <h1>Obrasci</h1>
        <p>Otpremi PDF i pripremi njegova polja za korišćenje u procesima.</p>
      </header>
      <div className="grid items-start gap-4 lg:grid-cols-[minmax(19rem,2fr)_minmax(0,3fr)]">
        <UploadTemplateForm onUpload={handleUpload} isUploading={upload.isPending} error={upload.error} />
        <section aria-labelledby="templates-title" className="grid min-w-0 gap-4 rounded-2xl border border-border bg-card p-5">
          <h2 id="templates-title" className="text-xl font-semibold tracking-tight">Obrasci ustanove</h2>
          {remove.error && (
            <div role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
              <p>{describeError(remove.error)}</p>
              {blockingProcesses.length > 0 && (
                <ul className="mt-1 list-disc pl-5">
                  {blockingProcesses.map((process) => (
                    <li key={process.id}>{process.name}</li>
                  ))}
                </ul>
              )}
            </div>
          )}
          {templates.isPending && <p className="text-sm text-muted-foreground">Učitavanje obrazaca…</p>}
          {templates.isError && (
            <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
              {describeError(templates.error)}
            </p>
          )}
          {templates.data && (
            <TemplateList
              templates={templates.data}
              onDelete={(template) => remove.mutate(template.id)}
              deletingId={remove.isPending ? remove.variables : undefined}
            />
          )}
        </section>
      </div>
    </main>
  )
}
