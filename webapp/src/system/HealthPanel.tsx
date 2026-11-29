import { formatTime } from '@/format/format-date'
import type { ComponentState, HealthReport } from './health-types'

type ComponentRow = { name: string; state: ComponentState; details: string | undefined }

export function HealthPanel({ report }: { report: HealthReport }) {
  const { api, database, analyzer } = report.components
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
    <section aria-labelledby="health-title" className="flex flex-col gap-3 rounded-xl border border-border bg-card p-5">
      <header className="flex flex-wrap items-baseline justify-between gap-2">
        <h2 id="health-title" className="text-lg font-semibold">Komponente servera</h2>
        <span className="text-sm text-muted-foreground">Provereno u {formatTime(report.checked_at)}</span>
      </header>
      <ul className="flex flex-col divide-y divide-border">
        {rows.map((row) => (
          <li key={row.name} className="flex flex-wrap items-center justify-between gap-2 py-2">
            <span className="flex flex-col">
              <span className="font-medium">{row.name}</span>
              {row.details && <span className="text-sm text-muted-foreground">{row.details}</span>}
            </span>
            <ComponentStateLabel state={row.state} />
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
