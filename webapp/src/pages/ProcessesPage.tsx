import { Link } from 'react-router'
import { describeError } from '@/api/describe-error'
import { useProcesses } from '@/processes'

export function ProcessesPage() {
  const processes = useProcesses()

  return (
    <main className="flex flex-col gap-6">
      <header className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-semibold">Procesi</h1>
        <Link to="/procesi/novi" className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:bg-primary/90">
          Nov proces
        </Link>
      </header>
      {processes.isPending && <p className="text-sm text-muted-foreground">Učitavanje procesa…</p>}
      {processes.isError && (
        <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
          {describeError(processes.error)}
        </p>
      )}
      {processes.data?.length === 0 && (
        <p className="text-sm text-muted-foreground">Ustanova još nema procesa. Napravi proces od potvrđenih obrazaca.</p>
      )}
      {processes.data && processes.data.length > 0 && (
        <ul aria-label="Procesi ustanove" className="flex flex-col divide-y divide-border rounded-xl border border-border bg-card">
          {processes.data.map((process) => (
            <li key={process.id} className="flex flex-col gap-1 px-4 py-3">
              <Link to={`/procesi/${process.id}`} className="font-medium text-primary hover:underline">
                {process.name}
              </Link>
              <span className="text-sm text-muted-foreground">
                {process.templates.map((template) => template.name).join(' · ')} · polja: {process.field_count}
              </span>
            </li>
          ))}
        </ul>
      )}
    </main>
  )
}
