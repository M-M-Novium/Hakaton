import { useState } from 'react'
import { Link, Navigate, useNavigate, useParams } from 'react-router'
import { describeError } from '@/api/describe-error'
import { ProcessQrCode, useDeleteProcess, useProcess, type ProcessDetail } from '@/processes'

export function ProcessDetailPage() {
  const { processId } = useParams()
  if (!processId) return <Navigate to="/procesi" replace />
  return <ProcessView key={processId} processId={processId} />
}

function ProcessView({ processId }: { processId: string }) {
  const process = useProcess(processId)

  if (process.isError) {
    return (
      <main className="flex flex-col gap-3">
        <Link to="/procesi" className="text-sm text-primary hover:underline">← Svi procesi</Link>
        <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">{describeError(process.error)}</p>
      </main>
    )
  }
  if (!process.data) return <p className="text-muted-foreground">Učitavanje procesa…</p>
  return <ProcessContent process={process.data} />
}

function ProcessContent({ process }: { process: ProcessDetail }) {
  const navigate = useNavigate()
  const remove = useDeleteProcess()
  const [isConfirmingDelete, setIsConfirmingDelete] = useState(false)

  return (
    <main className="flex flex-col gap-6">
      <header className="flex flex-col gap-1">
        <Link to="/procesi" className="text-sm text-primary hover:underline">← Svi procesi</Link>
        <h1 className="text-2xl font-semibold">{process.name}</h1>
      </header>

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-[1fr_auto]">
        <div className="flex flex-col gap-6">
          <section aria-labelledby="process-templates" className="flex flex-col gap-2 rounded-xl border border-border bg-card p-5">
            <h2 id="process-templates" className="text-lg font-semibold">Obrasci</h2>
            <ol className="list-decimal pl-5">
              {process.templates.map((template) => (
                <li key={template.id}>
                  <Link to={`/obrasci/${template.id}`} className="text-primary hover:underline">{template.name}</Link>
                </li>
              ))}
            </ol>
          </section>

          <section aria-labelledby="process-fields" className="flex flex-col gap-2 rounded-xl border border-border bg-card p-5">
            <h2 id="process-fields" className="text-lg font-semibold">Polja koja se traže od korisnika ({process.fields.length})</h2>
            <ul className="flex flex-col divide-y divide-border">
              {process.fields.map((field) => (
                <li key={field.key} className="flex flex-wrap justify-between gap-2 py-1.5 text-sm">
                  <span>{field.label}</span>
                  <span className="text-muted-foreground">{field.required ? 'obavezno' : 'nije obavezno'}</span>
                </li>
              ))}
            </ul>
          </section>
        </div>

        <section aria-labelledby="process-qr" className="flex flex-col items-center gap-3 rounded-xl border border-border bg-card p-5">
          <h2 id="process-qr" className="text-lg font-semibold">QR kod procesa</h2>
          <ProcessQrCode qrText={process.qr_text} processName={process.name} />
          <Link to={`/procesi/${process.id}/stampa`} className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:bg-primary/90">
            Stranica za štampu
          </Link>
        </section>
      </div>

      <div className="flex flex-wrap gap-2">
        <Link to={`/procesi/${process.id}/izmena`} className="rounded-md border border-border bg-card px-4 py-2 text-sm font-medium hover:bg-muted">
          Izmeni
        </Link>
        {isConfirmingDelete ? (
          <span role="alertdialog" aria-label="Potvrda brisanja" className="flex flex-wrap items-center gap-2 rounded-md border border-warning bg-warning/10 px-3 py-1.5 text-sm">
            Obrasci ostaju; QR kod procesa prestaje da važi.
            <button
              type="button"
              onClick={() => remove.mutate(process.id, { onSuccess: () => void navigate('/procesi', { replace: true }) })}
              disabled={remove.isPending}
              className="rounded-md bg-destructive px-3 py-1 font-medium text-destructive-foreground disabled:opacity-60"
            >
              Da, obriši proces
            </button>
            <button type="button" onClick={() => setIsConfirmingDelete(false)} className="rounded-md border border-border bg-card px-3 py-1 font-medium">
              Otkaži
            </button>
          </span>
        ) : (
          <button type="button" onClick={() => setIsConfirmingDelete(true)} className="rounded-md border border-border bg-card px-4 py-2 text-sm font-medium hover:bg-muted">
            Obriši proces
          </button>
        )}
      </div>
      {remove.error && (
        <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">{describeError(remove.error)}</p>
      )}
    </main>
  )
}
