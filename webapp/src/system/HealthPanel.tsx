import { formatTime } from '@/format/format-date'
import type { ComponentState, HealthReport } from './health-types'

type ComponentRow = { name: string; state: ComponentState; details: string | undefined }

const serverStatus = {
  healthy: { label: 'Sistem radi', color: 'bg-success/10 text-success' },
  degraded: { label: 'Sistem radi sa smetnjama', color: 'bg-warning-surface text-warning' },
  unhealthy: { label: 'Sistem nije dostupan', color: 'bg-destructive/10 text-destructive' },
} satisfies Record<HealthReport['status'], { label: string; color: string }>

export function HealthPanel({ report }: { report: HealthReport }) {
  const { api, database, analyzer } = report.components
  const status = serverStatus[report.status]
  const rows: ComponentRow[] = [
    { name: 'API', state: api.status, details: `verzija ${api.version}, ključeva u katalogu: ${api.catalog_keys}` },
    { name: 'Baza', state: database.status, details: undefined },
    {
      name: 'Analizator obrazaca',
      state: analyzer.status,
      details: analyzer.version ? `verzija ${analyzer.version}, ključeva u katalogu: ${analyzer.catalog_keys ?? '–'}` : undefined,
    },
  ]

  return (
    <section aria-labelledby="health-title" className="grid gap-4 rounded-2xl border border-border bg-card p-4 sm:p-5">
      <header className="flex flex-wrap items-center justify-between gap-3">
        <div className="grid gap-1">
          <h2 id="health-title" className="text-xl font-semibold tracking-tight">Komponente servera</h2>
          <span className="text-sm text-muted-foreground">Provereno u {formatTime(report.checked_at)}</span>
        </div>
        <span className={`rounded-lg px-3 py-1.5 text-sm font-semibold ${status.color}`}>{status.label}</span>
      </header>
      <ul className="grid gap-3 md:grid-cols-3">
        {rows.map((row) => (
          <li key={row.name} className="grid content-start gap-2 rounded-xl border border-border bg-background p-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h3 className="text-lg font-semibold tracking-tight">{row.name}</h3>
              <ComponentStateLabel state={row.state} />
            </div>
            {row.details && <p className="break-words text-sm text-muted-foreground">{row.details}</p>}
          </li>
        ))}
      </ul>
    </section>
  )
}

function ComponentStateLabel({ state }: { state: ComponentState }) {
  return state === 'up' ? (
    <span className="rounded-full bg-success/15 px-3 py-1 text-sm font-medium text-success">Radi</span>
  ) : (
    <span className="rounded-full bg-destructive/15 px-3 py-1 text-sm font-medium text-destructive">Ne radi</span>
  )
}
