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
    <form onSubmit={handleSubmit} aria-labelledby="upload-title" className="flex flex-col gap-3 rounded-xl border border-border bg-card p-5">
      <h2 id="upload-title" className="text-lg font-semibold">Otpremi obrazac</h2>
      <p className="text-sm text-muted-foreground">
        PDF sa poljima za popunjavanje (AcroForm), najviše 10 MB. Sistem predlaže mapiranje polja, a ti ga potvrđuješ.
      </p>
      <label className="flex flex-col gap-1 text-sm font-medium">
        PDF fajl
        <input
          type="file"
          accept="application/pdf,.pdf"
          onChange={(event) => setFile(event.target.files?.[0])}
          className="text-sm font-normal"
        />
      </label>
      <label className="flex flex-col gap-1 text-sm font-medium">
        Naziv (nije obavezno; inače naziv fajla)
        <input
          value={name}
          onChange={(event) => setName(event.target.value)}
          className="rounded-md border border-border bg-background px-3 py-2 font-normal"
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
          className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:bg-primary/90 disabled:opacity-60"
        >
          {isUploading ? 'Otpremanje i analiza…' : 'Otpremi i analiziraj'}
        </button>
      </div>
    </form>
  )
}
