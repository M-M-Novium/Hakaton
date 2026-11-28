import { useState } from 'react'
import { describeError } from '@/api/describe-error'

type FinishKind = 'printed' | 'dismissed'

type FinishSubmissionProps = {
  canPrint: boolean
  onConfirm: (kind: FinishKind) => void
  isPending: boolean
  error: Error | null
}

const confirmLabels: Record<FinishKind, { ask: string; confirm: string }> = {
  printed: { ask: 'Potvrdi da su dokumenti odštampani.', confirm: 'Da, odštampano je' },
  dismissed: { ask: 'Potvrdi da odbacuješ ovaj podnesak.', confirm: 'Da, odbaci' },
}

/** "Odštampano" and dismissal both delete the client's data for good, so each asks once more first. */
export function FinishSubmission({ canPrint, onConfirm, isPending, error }: FinishSubmissionProps) {
  const [pendingKind, setPendingKind] = useState<FinishKind>()

  if (pendingKind) {
    const labels = confirmLabels[pendingKind]
    return (
      <section role="alertdialog" aria-labelledby="finish-warning" className="flex flex-col gap-3 rounded-xl border border-warning bg-warning/10 p-5">
        <p id="finish-warning" className="font-medium">
          {labels.ask} Podaci stranke i dokumenti se trajno brišu sa servera i iz pregledača.
        </p>
        <div className="flex flex-wrap gap-2">
          <button
            type="button"
            onClick={() => onConfirm(pendingKind)}
            disabled={isPending}
            className="rounded-md bg-destructive px-4 py-2 text-sm font-medium text-destructive-foreground hover:bg-destructive/90 disabled:opacity-60"
          >
            {isPending ? 'Brisanje…' : labels.confirm}
          </button>
          <button
            type="button"
            onClick={() => setPendingKind(undefined)}
            disabled={isPending}
            className="rounded-md border border-border bg-card px-4 py-2 text-sm font-medium hover:bg-muted"
          >
            Otkaži
          </button>
        </div>
        {error && (
          <p role="alert" className="text-sm text-destructive">
            {describeError(error)}
          </p>
        )}
      </section>
    )
  }

  return (
    <div className="flex flex-wrap gap-2">
      {canPrint && (
        <button
          type="button"
          onClick={() => setPendingKind('printed')}
          className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:bg-primary/90"
        >
          Odštampano
        </button>
      )}
      <button
        type="button"
        onClick={() => setPendingKind('dismissed')}
        className="rounded-md border border-border bg-card px-4 py-2 text-sm font-medium hover:bg-muted"
      >
        {canPrint ? 'Stranka odustaje – odbaci' : 'Odbaci podnesak'}
      </button>
    </div>
  )
}
