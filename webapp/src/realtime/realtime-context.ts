import { createContext } from 'react'
import type { ConnectionStatus, DeskConnection } from './realtime-types'

export type RealtimeContextValue = {
  status: ConnectionStatus
  connection: DeskConnection | undefined
}

export const RealtimeContext = createContext<RealtimeContextValue>({ status: 'disconnected', connection: undefined })
