import type { ConnectionStatus, CreateDeskConnection, DeskConnection, DeskEvents } from '@/realtime'

type Handler = (payload: never) => void

/** In-memory desk channel for tests: the test drives status changes and events by hand. */
export function createFakeDeskConnection() {
  const statusHandlers = new Set<(status: ConnectionStatus) => void>()
  const eventHandlers = new Map<string, Set<Handler>>()
  const tokens: (string | undefined)[] = []
  let isStarted = false

  const connection: DeskConnection = {
    start() {
      isStarted = true
    },
    async stop() {
      isStarted = false
    },
    on(event, handler) {
      const handlers = eventHandlers.get(event) ?? new Set<Handler>()
      handlers.add(handler)
      eventHandlers.set(event, handlers)
      return () => handlers.delete(handler)
    },
    onStatusChange(handler) {
      statusHandlers.add(handler)
      return () => statusHandlers.delete(handler)
    },
  }

  const create: CreateDeskConnection = ({ getToken }) => {
    tokens.push(getToken())
    return connection
  }

  return {
    create,
    get isStarted() {
      return isStarted
    },
    tokens,
    setStatus(status: ConnectionStatus) {
      statusHandlers.forEach((handler) => handler(status))
    },
    emit<E extends keyof DeskEvents>(event: E, payload: DeskEvents[E]) {
      // Handlers are stored per event name, so every handler under `event` expects DeskEvents[E].
      eventHandlers.get(event)?.forEach((handler) => (handler as (value: DeskEvents[E]) => void)(payload))
    },
  }
}
