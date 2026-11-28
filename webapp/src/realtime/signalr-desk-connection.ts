import { HubConnectionBuilder, LogLevel, type RetryContext } from '@microsoft/signalr'
import type { ConnectionStatus, CreateDeskConnection, DeskEvents, DeskEventName } from './realtime-types'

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

export const createSignalRDeskConnection: CreateDeskConnection = ({ getToken }) => {
  const hub = new HubConnectionBuilder()
    .withUrl(deskHubPath, { accessTokenFactory: () => getToken() ?? '' })
    .withAutomaticReconnect({ nextRetryDelayInMilliseconds: nextRetryDelayMs })
    .configureLogging(LogLevel.Warning)
    .build()

  const statusHandlers = new Set<(status: ConnectionStatus) => void>()
  let isStopped = false
  let startAttempt = 0
  let retryTimer: ReturnType<typeof setTimeout> | undefined
  // React StrictMode stops and restarts the channel immediately; start() must wait for that stop.
  let pendingStop: Promise<void> = Promise.resolve()

  function emitStatus(status: ConnectionStatus) {
    statusHandlers.forEach((handler) => handler(status))
  }

  // start() fails outright when the server is down at first connect; automatic reconnect only covers
  // connections that were established, so the first connect retries here with the same backoff.
  async function connect() {
    await pendingStop
    if (isStopped) return
    emitStatus(startAttempt === 0 ? 'connecting' : 'reconnecting')
    try {
      await hub.start()
      startAttempt = 0
      emitStatus('connected')
    } catch {
      if (isStopped) return
      const delayMs = nextRetryDelayMs({ previousRetryCount: startAttempt })
      startAttempt += 1
      emitStatus('reconnecting')
      retryTimer = setTimeout(() => void connect(), delayMs)
    }
  }

  hub.onreconnecting(() => emitStatus('reconnecting'))
  hub.onreconnected(() => emitStatus('connected'))
  hub.onclose(() => {
    if (isStopped) {
      emitStatus('disconnected')
      return
    }
    startAttempt = 1
    void connect()
  })

  return {
    start() {
      isStopped = false
      void connect()
    },
    async stop() {
      isStopped = true
      clearTimeout(retryTimer)
      pendingStop = hub.stop()
      await pendingStop
      emitStatus('disconnected')
    },
    on<E extends DeskEventName>(event: E, handler: (payload: DeskEvents[E]) => void) {
      hub.on(event, handler)
      return () => hub.off(event, handler)
    },
    onStatusChange(handler) {
      statusHandlers.add(handler)
      return () => statusHandlers.delete(handler)
    },
  }
}
