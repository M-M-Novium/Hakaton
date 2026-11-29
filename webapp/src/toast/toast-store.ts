// Short notices for the whole app ("toast"): any code can show one, even a mutation hook outside React render,
// and <Toaster /> draws them. The list lives here, outside React, so hooks and event handlers share one queue.

export type ToastKind = 'success' | 'error' | 'info'

export type ToastAction = { label: string; onClick: () => void }

export type Toast = {
  id: number
  kind: ToastKind
  title: string
  description?: string
  action?: ToastAction
  /** Milliseconds before it closes by itself; errors stay longer so they can be read. */
  duration: number
}

type ToastOptions = { description?: string; action?: ToastAction; duration?: number }

const MAX_VISIBLE = 4
const defaultDuration: Record<ToastKind, number> = { success: 4500, info: 4500, error: 8000 }

let toasts: readonly Toast[] = []
let nextId = 1
const listeners = new Set<() => void>()

function emit() {
  for (const listener of listeners) listener()
}

function show(kind: ToastKind, title: string, options: ToastOptions = {}): number {
  const id = nextId++
  const item: Toast = { id, kind, title, duration: options.duration ?? defaultDuration[kind], ...options }
  // The newest notice goes last (shown at the bottom, nearest to the corner); the oldest drops off.
  toasts = [...toasts, item].slice(-MAX_VISIBLE)
  emit()
  return id
}

export const toast = {
  success: (title: string, options?: ToastOptions) => show('success', title, options),
  error: (title: string, options?: ToastOptions) => show('error', title, options),
  info: (title: string, options?: ToastOptions) => show('info', title, options),
  dismiss(id: number) {
    if (!toasts.some((item) => item.id === id)) return
    toasts = toasts.filter((item) => item.id !== id)
    emit()
  },
}

export function subscribeToasts(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

export function getToasts(): readonly Toast[] {
  return toasts
}

/** Removes every notice (sign-out, tests). */
export function clearToasts() {
  if (toasts.length === 0) return
  toasts = []
  emit()
}
