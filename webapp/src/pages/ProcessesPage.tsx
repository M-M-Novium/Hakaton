import { Link } from 'react-router'
import { describeError } from '@/api/describe-error'
import { useProcesses } from '@/processes'

export function ProcessesPage() {
  const processes = useProcesses()

  return (
    <main className="grid gap-4">
      <header className="workspace-banner">
        <h1>Procesi</h1>
        <p>Poveži potvrđene obrasce i pripremi QR kod za uslugu.</p>
      </header>
      <section aria-labelledby="process-list-title" className="grid gap-4 rounded-2xl border border-border bg-card p-4 sm:p-5">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h2 id="process-list-title" className="text-xl font-semibold tracking-tight">Procesi ustanove</h2>
          <Link to="/procesi/novi" className="inline-flex min-h-11 items-center rounded-lg bg-primary px-4 py-2 font-semibold text-primary-foreground hover:bg-primary/90">
            Nov proces
          </Link>
        </div>
        {processes.isPending && <p className="text-sm text-muted-foreground">Učitavanje procesa…</p>}
        {processes.isError && (
          <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
            {describeError(processes.error)}
          </p>
        )}
        {processes.data?.length === 0 && (
          <p className="rounded-xl bg-accent-surface p-5 text-muted-foreground">Ustanova još nema procesa. Napravi proces od potvrđenih obrazaca.</p>
        )}
        {processes.data && processes.data.length > 0 && (
          <ul aria-label="Procesi ustanove" className="grid gap-3 md:grid-cols-2">
            {processes.data.map((process) => (
              <li key={process.id} className="min-w-0">
                <Link to={`/procesi/${process.id}`} className="group grid h-full gap-2 rounded-xl border border-border bg-background px-4 py-4 hover:border-primary/40 hover:bg-accent-surface">
                  <span className="flex items-start justify-between gap-3 text-lg font-semibold text-primary">
                    <span className="min-w-0 break-words">{process.name}</span>
                    <span aria-hidden="true" className="motion-safe:transition-transform motion-safe:group-hover:translate-x-1">→</span>
                  </span>
                  <span className="break-words text-sm text-muted-foreground">{process.templates.map((template) => template.name).join(' · ')}</span>
                  <span className="justify-self-start rounded-md bg-accent-surface px-2 py-1 text-xs font-semibold text-primary">Polja: {process.field_count}</span>
                </Link>
              </li>
            ))}
          </ul>
        )}
      </section>
    </main>
  )
}
