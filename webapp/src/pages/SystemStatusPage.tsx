import { describeError } from '@/api/describe-error'
import { ConnectionStatusBadge, useConnectionStatus } from '@/realtime'
import { HealthPanel, useHealth } from '@/system'

export function SystemStatusPage() {
  const health = useHealth()
  const connectionStatus = useConnectionStatus()

  return (
    <main className="grid gap-4">
      <header className="workspace-banner">
        <h1>Stanje sistema</h1>
        <p>Proveri dostupnost servisa i prijem podnesaka uživo.</p>
      </header>

      {health.data && <HealthPanel report={health.data} />}
      {health.isPending && <p role="status" className="rounded-2xl border border-border bg-card p-5 text-muted-foreground">Provera stanja…</p>}
      {health.isError && !health.data && (
        <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
          {describeError(health.error)}
        </p>
      )}

      <section aria-labelledby="live-title" className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-accent-border bg-accent-surface p-5">
        <h2 id="live-title" className="text-xl font-semibold tracking-tight">Veza uživo sa šalterom</h2>
        <ConnectionStatusBadge status={connectionStatus} />
      </section>
    </main>
  )
}
