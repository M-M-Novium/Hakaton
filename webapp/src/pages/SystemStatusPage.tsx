import { describeError } from '@/api/describe-error'
import { ConnectionStatusBadge, useConnectionStatus } from '@/realtime'
import { HealthPanel, useHealth } from '@/system'

export function SystemStatusPage() {
  const health = useHealth()
  const connectionStatus = useConnectionStatus()

  return (
    <main className="flex flex-col gap-6">
      <h1 className="text-2xl font-semibold">Stanje sistema</h1>

      {health.data && <HealthPanel report={health.data} />}
      {health.isPending && <p className="text-muted-foreground">Provera stanja…</p>}
      {health.isError && !health.data && (
        <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
          {describeError(health.error)}
        </p>
      )}

      <section aria-labelledby="live-title" className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-border bg-card p-5">
        <h2 id="live-title" className="text-lg font-semibold">Veza uživo sa šalterom</h2>
        <ConnectionStatusBadge status={connectionStatus} />
      </section>
    </main>
  )
}
