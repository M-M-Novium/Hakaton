import { HubConnectionState } from '@microsoft/signalr'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ConnectionStatus } from './realtime-types'
import { createDeskConnectionOnHub, type DeskHub } from './signalr-desk-connection'

const connectLatencyMs = 50

/** Mimics HubConnection: start() only from Disconnected, stop() aborts a pending start and fires onclose. */
function createFakeHub({ isServerUp }: { isServerUp: () => boolean }) {
  const closeHandlers: ((error?: Error) => void)[] = []
  let abortPendingStart: (() => void) | undefined
  let startCalls = 0

  const hub = {
    state: HubConnectionState.Disconnected,
    start() {
      startCalls += 1
      if (hub.state !== HubConnectionState.Disconnected) {
        return Promise.reject(new Error("Cannot start a HubConnection that is not in the 'Disconnected' state."))
      }
      hub.state = HubConnectionState.Connecting
      return new Promise<void>((resolve, reject) => {
        const timer = setTimeout(() => {
          abortPendingStart = undefined
          if (!isServerUp()) {
            hub.state = HubConnectionState.Disconnected
            reject(new Error('Failed to complete negotiation with the server'))
            return
          }
          hub.state = HubConnectionState.Connected
          resolve()
        }, connectLatencyMs)
        abortPendingStart = () => {
          clearTimeout(timer)
          reject(new Error('The connection was stopped during negotiation.'))
        }
      })
    },
    async stop() {
      if (hub.state === HubConnectionState.Disconnected) return
      abortPendingStart?.()
      abortPendingStart = undefined
      hub.state = HubConnectionState.Disconnected
      closeHandlers.forEach((handler) => handler())
    },
    on() {},
    off() {},
    onclose(handler: (error?: Error) => void) {
      closeHandlers.push(handler)
    },
    onreconnecting() {},
    onreconnected() {},
  }

  return {
    // The fake implements exactly the members DeskHub picks; the cast only drops SignalR's overloads.
    hub: hub as unknown as DeskHub,
    get startCalls() {
      return startCalls
    },
  }
}

function recordStatuses(connection: ReturnType<typeof createDeskConnectionOnHub>) {
  const statuses: ConnectionStatus[] = []
  connection.onStatusChange((status) => statuses.push(status))
  return statuses
}

describe('createDeskConnectionOnHub', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })
  afterEach(() => {
    vi.useRealTimers()
  })

  it('stays connected after the StrictMode start → stop → start sequence', async () => {
    const fake = createFakeHub({ isServerUp: () => true })
    const connection = createDeskConnectionOnHub(fake.hub)
    const statuses = recordStatuses(connection)

    connection.start()
    void connection.stop()
    connection.start()
    await vi.advanceTimersByTimeAsync(60_000)

    expect(statuses.at(-1)).toBe('connected')
    expect(statuses).not.toContain('reconnecting')
    expect(fake.startCalls).toBe(1)
  })

  it('keeps retrying while the server is down and connects once it is back', async () => {
    let isServerUp = false
    const fake = createFakeHub({ isServerUp: () => isServerUp })
    const connection = createDeskConnectionOnHub(fake.hub)
    const statuses = recordStatuses(connection)

    connection.start()
    await vi.advanceTimersByTimeAsync(30_000)
    expect(statuses.at(-1)).toBe('reconnecting')

    isServerUp = true
    await vi.advanceTimersByTimeAsync(15_000)
    expect(statuses.at(-1)).toBe('connected')
  })

  it('stops retrying after stop()', async () => {
    const fake = createFakeHub({ isServerUp: () => false })
    const connection = createDeskConnectionOnHub(fake.hub)
    const statuses = recordStatuses(connection)

    connection.start()
    await vi.advanceTimersByTimeAsync(5_000)
    await connection.stop()
    const callsAtStop = fake.startCalls
    await vi.advanceTimersByTimeAsync(60_000)

    expect(fake.startCalls).toBe(callsAtStop)
    expect(statuses.at(-1)).toBe('disconnected')
  })
})
