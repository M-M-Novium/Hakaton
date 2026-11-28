import {
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
  type HubConnection,
  type RetryContext,
} from '@microsoft/signalr'
import type { ConnectionStatus, CreateDeskConnection, DeskConnection, DeskEvents, DeskEventName } from './realtime-types'

export const deskHubPath = '/hubs/desk'

const firstRetryDelayMs = 1_000
const maxRetryDelayMs = 10_000

/**
 * SignalR's default reconnect gives up after four attempts; the desk must come back on its own
 * whenever the server does (spec realtime-channel), so this retries forever with a capped backoff.
 */
export function nextRetryDelayMs({ previousRetryCount }: Pick<RetryContext, 'previousRetryCount'>) {
  return Math.min(firstRetryDelayMs * 2 ** previousRetryCount, maxRetryDelayMs)
}

export const createSignalRDeskConnection: CreateDeskConnection = ({ getToken }) =>
  createDeskConnectionOnHub(
    new HubConnectionBuilder()
      .withUrl(deskHubPath, { accessTokenFactory: () => getToken() ?? '' })
      .withAutomaticReconnect({ nextRetryDelayInMilliseconds: nextRetryDelayMs })
      .configureLogging(LogLevel.Warning)
      .build(),
  )

/** The parts of a SignalR HubConnection this module uses; tests pass a fake. */
export type DeskHub = Pick<HubConnection, 'start' | 'stop' | 'on' | 'off' | 'onclose' | 'onreconnecting' | 'onreconnected' | 'state'>

/**
 * Drives one hub through start/stop cycles. React StrictMode runs start → stop → start immediately, so every
 * cycle gets a run number: work belonging to an older run (a pending connect, a scheduled retry, the close
 * caused by our own stop) is ignored instead of fighting the current run.
 */
export function createDeskConnectionOnHub(hub: DeskHub): DeskConnection {
  const statusHandlers = new Set<(status: ConnectionStatus) => void>()
  let currentRun = 0
  let stopsInFlight = 0
  let retryTimer: ReturnType<typeof setTimeout> | undefined
  let pendingStop: Promise<void> = Promise.resolve()

  function emitStatus(status: ConnectionStatus) {
    statusHandlers.forEach((handler) => handler(status))
  }

  // start() fails outright when the server is down at first connect; automatic reconnect only covers
  // connections that were established, so connecting retries here with the same backoff.
  async function connect(run: number, attempt: number) {
    await pendingStop
    if (run !== currentRun) return
    if (hub.state === HubConnectionState.Connected) {
      emitStatus('connected')
      return
    }

    emitStatus(attempt === 0 ? 'connecting' : 'reconnecting')
    try {
      await hub.start()
      if (run === currentRun) emitStatus('connected')
    } catch {
      if (run !== currentRun) return
      emitStatus('reconnecting')
      retryTimer = setTimeout(() => void connect(run, attempt + 1), nextRetryDelayMs({ previousRetryCount: attempt }))
    }
  }

  hub.onreconnecting(() => emitStatus('reconnecting'))
  hub.onreconnected(() => emitStatus('connected'))
  // Fires after automatic reconnect gives up, or after our own stop(); only the first needs a new connect.
  hub.onclose(() => {
    if (stopsInFlight > 0) return
    void connect(currentRun, 1)
  })

  return {
    start() {
      currentRun += 1
      void connect(currentRun, 0)
    },
    async stop() {
      currentRun += 1
      const stopRun = currentRun
      clearTimeout(retryTimer)
      stopsInFlight += 1
      pendingStop = hub.stop()
      try {
        await pendingStop
      } finally {
        stopsInFlight -= 1
      }
      if (stopRun === currentRun) emitStatus('disconnected')
    },
    on<E extends DeskEventName>(event: E, handler: (payload: DeskEvents[E]) => void) {
      // SignalR treats a handler's return value as a client result for the server; events never return one.
      const listener = (payload: DeskEvents[E]) => {
        handler(payload)
      }
      hub.on(event, listener)
      return () => hub.off(event, listener)
    },
    onStatusChange(handler) {
      statusHandlers.add(handler)
      return () => statusHandlers.delete(handler)
    },
  }
}
