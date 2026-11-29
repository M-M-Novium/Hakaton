import { useEffect, useRef, useState, useSyncExternalStore } from 'react'
import { getToasts, subscribeToasts, toast, type Toast } from './toast-store'

const kindStyles: Record<Toast['kind'], { box: string; mark: string; symbol: string }> = {
  success: { box: 'border-success/40', mark: 'bg-success text-success-foreground', symbol: '✓' },
  error: { box: 'border-destructive/50', mark: 'bg-destructive text-destructive-foreground', symbol: '!' },
  info: { box: 'border-border', mark: 'bg-primary text-primary-foreground', symbol: 'i' },
}

/** The notices in the bottom-right corner (full width at the bottom on a phone). */
export function Toaster() {
  const toasts = useSyncExternalStore(subscribeToasts, getToasts, getToasts)
  return (
    <section
      aria-label="Obaveštenja"
      className="pointer-events-none fixed inset-x-0 bottom-0 z-50 flex flex-col items-stretch gap-2 p-4 sm:inset-x-auto sm:right-0 sm:w-[24rem]"
    >
      {toasts.map((item) => (
        <ToastItem key={item.id} item={item} />
      ))}
    </section>
  )
}

function ToastItem({ item }: { item: Toast }) {
  const [paused, setPaused] = useState(false)
  const remaining = useRef(item.duration)

  // Closes by itself; hovering or focusing the notice pauses the countdown so it can be read or its button used.
  useEffect(() => {
    if (paused) return
    const started = Date.now()
    const timer = window.setTimeout(() => toast.dismiss(item.id), remaining.current)
    return () => {
      window.clearTimeout(timer)
      remaining.current -= Date.now() - started
    }
  }, [paused, item.id])

  const style = kindStyles[item.kind]
  return (
    <div
      role={item.kind === 'error' ? 'alert' : 'status'}
      onMouseEnter={() => setPaused(true)}
      onMouseLeave={() => setPaused(false)}
      onFocus={() => setPaused(true)}
      onBlur={() => setPaused(false)}
      className={`pointer-events-auto flex items-start gap-3 rounded-xl border bg-card p-3 text-card-foreground shadow-lg motion-safe:animate-[toast-in_180ms_ease-out] ${style.box}`}
    >
      <span aria-hidden="true" className={`mt-0.5 grid size-6 shrink-0 place-items-center rounded-full text-sm font-bold ${style.mark}`}>
        {style.symbol}
      </span>
      <div className="min-w-0 flex-1">
        <p className="font-medium">{item.title}</p>
        {item.description && <p className="mt-0.5 text-sm text-muted-foreground">{item.description}</p>}
        {item.action && (
          <button
            type="button"
            onClick={() => {
              item.action?.onClick()
              toast.dismiss(item.id)
            }}
            className="mt-2 rounded-md border border-border px-2.5 py-1 text-sm font-medium hover:bg-muted focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
          >
            {item.action.label}
          </button>
        )}
      </div>
      <button
        type="button"
        aria-label="Zatvori obaveštenje"
        onClick={() => toast.dismiss(item.id)}
        className="-m-1 rounded-md px-2 py-1 text-muted-foreground hover:bg-muted hover:text-foreground focus-visible:outline-2 focus-visible:outline-primary"
      >
        ×
      </button>
    </div>
  )
}
