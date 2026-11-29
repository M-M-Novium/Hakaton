import { Link, Navigate, useParams } from 'react-router'
import { describeError } from '@/api/describe-error'
import { useAuth } from '@/auth'
import { ProcessQrCode, useProcess } from '@/processes'

const printSizePx = 320

/** A clean page to print the permanent QR code for the desk or the institution's website. */
export function ProcessQrPrintPage() {
  const { processId } = useParams()
  if (!processId) return <Navigate to="/procesi" replace />
  return <ProcessQrSheet key={processId} processId={processId} />
}

function ProcessQrSheet({ processId }: { processId: string }) {
  const { session } = useAuth()
  const process = useProcess(processId)

  if (process.isError) {
    return <p role="alert" className="p-6 text-destructive">{describeError(process.error)}</p>
  }
  if (!process.data) return <p className="p-6 text-muted-foreground">Učitavanje…</p>

  return (
    <main className="mx-auto flex min-h-screen max-w-xl flex-col items-center justify-center gap-6 bg-white p-8 text-center text-black">
      <div className="flex gap-2 print:hidden">
        <button type="button" onClick={() => window.print()} className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-primary-foreground">
          Štampaj
        </button>
        <Link to={`/procesi/${process.data.id}`} className="rounded-md border border-border px-4 py-2 text-sm font-medium">
          Nazad
        </Link>
      </div>
      <p className="text-lg">{session?.user.institution.name}</p>
      <h1 className="text-3xl font-semibold">{process.data.name}</h1>
      <ProcessQrCode qrText={process.data.qr_text} processName={process.data.name} sizePx={printSizePx} />
      <p className="text-lg">Skenirajte kod aplikacijom TapNi, popunite podatke i prislonite telefon na terminal na šalteru.</p>
    </main>
  )
}
