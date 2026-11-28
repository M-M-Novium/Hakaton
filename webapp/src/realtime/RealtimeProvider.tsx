import { useEffect, useState, type ReactNode } from 'react'
import { useAuth } from '@/auth'
import { RealtimeContext } from './realtime-context'
import type { ConnectionStatus, CreateDeskConnection } from './realtime-types'
import { createSignalRDeskConnection } from './signalr-desk-connection'

type RealtimeProviderProps = {
  children: ReactNode
  createConnection?: CreateDeskConnection
}

/** Opens the desk's live channel while a clerk is signed in and closes it on sign-out. */
export function RealtimeProvider({ children, createConnection = createSignalRDeskConnection }: RealtimeProviderProps) {
  const { session } = useAuth()

  if (!session) {
    return <RealtimeContext value={{ status: 'disconnected', connection: undefined }}>{children}</RealtimeContext>
  }

  // A new token means a new channel: the key resets the connection and its status.
  return (
    <DeskChannel key={session.accessToken} token={session.accessToken} createConnection={createConnection}>
      {children}
    </DeskChannel>
  )
}

type DeskChannelProps = {
  children: ReactNode
  token: string
  createConnection: CreateDeskConnection
}

function DeskChannel({ children, token, createConnection }: DeskChannelProps) {
  const [connection] = useState(() => createConnection({ getToken: () => token }))
  const [status, setStatus] = useState<ConnectionStatus>('connecting')

  useEffect(() => {
    const stopListening = connection.onStatusChange(setStatus)
    connection.start()
    return () => {
      stopListening()
      void connection.stop()
    }
  }, [connection])

  return <RealtimeContext value={{ status, connection }}>{children}</RealtimeContext>
}
