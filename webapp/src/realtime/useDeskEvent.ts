import { use, useEffect, useEffectEvent } from 'react'
import { RealtimeContext } from './realtime-context'
import type { DeskEventName, DeskEvents } from './realtime-types'

/** Calls `handler` for every `event` the desk receives while the live channel is open. */
export function useDeskEvent<E extends DeskEventName>(event: E, handler: (payload: DeskEvents[E]) => void) {
  const { connection } = use(RealtimeContext)
  const handleEvent = useEffectEvent(handler)

  useEffect(() => {
    if (!connection) return
    return connection.on(event, (payload) => handleEvent(payload))
  }, [connection, event])
}

export function useConnectionStatus() {
  return use(RealtimeContext).status
}
