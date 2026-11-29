import { useState, type FormEvent } from 'react'
import { describeError } from '@/api/describe-error'

type UploadTemplateFormProps = {
  onUpload: (upload: { file: File; name: string }) => void
  isUploading: boolean
  error: Error | null
}

export function UploadTemplateForm({ onUpload, isUploading, error }: UploadTemplateFormProps) {
  const [file, setFile] = useState<File>()
  const [name, setName] = useState('')

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (file) onUpload({ file, name })
  }

  return (
    <form onSubmit={handleSubmit} aria-labelledby="upload-title" className="flex min-w-0 flex-col gap-4 rounded-2xl border border-border bg-card p-5">
      <h2 id="upload-title" className="text-xl font-semibold tracking-tight">Otpremi obrazac</h2>
      <p className="text-sm text-muted-foreground">
        PDF sa poljima za popunjavanje (AcroForm), najviše 10 MB. Sistem predlaže mapiranje polja, a ti ga potvrđuješ.
      </p>
      <label className="flex flex-col gap-1 text-sm font-medium">
        PDF fajl
        <input
          type="file"
          accept="application/pdf,.pdf"
          onChange={(event) => setFile(event.target.files?.[0])}
          className="w-full rounded-lg border border-accent-border bg-accent-surface p-2 text-sm font-normal file:mr-3 file:cursor-pointer file:rounded-md file:border-0 file:bg-card file:px-3 file:py-2 file:font-semibold file:text-primary"
        />
      </label>
      <label className="flex flex-col gap-1 text-sm font-medium">
        Naziv (nije obavezno; inače naziv fajla)
        <input
          value={name}
          onChange={(event) => setName(event.target.value)}
          className="min-h-11 rounded-lg border border-border bg-background px-3 py-2 text-base font-normal"
        />
      </label>
      {error && (
        <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
          {describeError(error)}
        </p>
      )}
      <div>
        <button
          type="submit"
          disabled={!file || isUploading}
          className="min-h-11 rounded-lg bg-primary px-4 py-2 font-semibold text-primary-foreground hover:bg-primary/90 disabled:opacity-60"
        >
          {isUploading ? 'Otpremanje i analiza…' : 'Otpremi i analiziraj'}
        </button>
      </div>
    </form>
  )
}
