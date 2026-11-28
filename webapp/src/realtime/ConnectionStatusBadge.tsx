import type { ConnectionStatus } from './realtime-types'

const presentation: Record<ConnectionStatus, { label: string; dotClass: string }> = {
  connecting: { label: 'Povezivanje…', dotClass: 'bg-warning' },
  connected: { label: 'Uživo povezano', dotClass: 'bg-success' },
  reconnecting: { label: 'Veza prekinuta – ponovno povezivanje…', dotClass: 'bg-destructive animate-pulse' },
  disconnected: { label: 'Nije povezano', dotClass: 'bg-muted-foreground' },
}

export function ConnectionStatusBadge({ status }: { status: ConnectionStatus }) {
  const { label, dotClass } = presentation[status]

  return (
    <span role="status" className="inline-flex items-center gap-2 rounded-full border border-border px-3 py-1 text-xs font-medium">
      <span aria-hidden="true" className={`size-2 rounded-full ${dotClass}`} />
      {label}
    </span>
  )
}
