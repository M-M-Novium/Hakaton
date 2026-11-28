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
    <main className="flex flex-col gap-6">
      <h1 className="text-2xl font-semibold">Obrasci</h1>
      <UploadTemplateForm onUpload={handleUpload} isUploading={upload.isPending} error={upload.error} />

      <section aria-labelledby="templates-title" className="flex flex-col gap-3">
        <h2 id="templates-title" className="text-lg font-semibold">Obrasci ustanove</h2>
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
    </main>
  )
}
