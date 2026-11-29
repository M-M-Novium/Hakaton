import { describeError } from '@/api/describe-error'
import { formatTime } from '@/format/format-date'
import type { ReceivedSignal } from './useTestSignal'

type TestSignalPanelProps = {
  onSend: () => void
  isSending: boolean
  isLive: boolean
  sendError: Error | null
  lastReceived: ReceivedSignal | undefined
}

export function TestSignalPanel({ onSend, isSending, isLive, sendError, lastReceived }: TestSignalPanelProps) {
  return (
    <section aria-labelledby="test-signal-title" className="flex flex-col gap-3 rounded-xl border border-border bg-card p-5">
      <header className="flex flex-col gap-1">
        <h2 id="test-signal-title" className="text-xl font-semibold">Probni signal</h2>
        <p className="text-base text-muted-foreground">
          Šalje signal ovom šalteru preko servera i proverava da veza uživo radi.
        </p>
      </header>

      <div>
        <button
          type="button"
          onClick={onSend}
          disabled={isSending || !isLive}
          className="min-h-11 rounded-md bg-primary px-4 py-2 font-medium text-primary-foreground hover:bg-primary/90 disabled:opacity-60"
        >
          {isSending ? 'Slanje…' : 'Pošalji probni signal'}
        </button>
      </div>

      {!isLive && <p className="text-sm text-muted-foreground">Signal se može poslati kad je veza uživo uspostavljena.</p>}

      {sendError && (
        <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
          {describeError(sendError)}
        </p>
      )}

      <p aria-live="polite" className="text-sm">
        {lastReceived
          ? `Signal primljen u ${formatTime(lastReceived.receivedAt)} (poslao: ${lastReceived.senderName}, u ${formatTime(lastReceived.sentAt)}).`
          : 'Još nije primljen nijedan signal.'}
      </p>
    </section>
  )
}
