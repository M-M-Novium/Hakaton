// Event names and payloads from contracts/realtime-events.md. Events never carry field values.

export type ConnectionStatus = 'connecting' | 'connected' | 'reconnecting' | 'disconnected'

export type PingEvent = {
  ping_id: string
  desk_id: string
  sent_at: string
  sender: { user_id: string; name: string }
}

export type SubmissionSummary = {
  submission_id: string
  desk_id: string
  status: 'received' | 'rejected'
  process: { id: string; name: string }
  received_at: string
  document_count: number
  failed_document_count: number
}

export type SubmissionRemovedEvent = {
  submission_id: string
  desk_id: string
  reason: 'printed' | 'dismissed' | 'expired'
}

export type DeskEvents = {
  Ping: PingEvent
  SubmissionReceived: SubmissionSummary
  SubmissionRemoved: SubmissionRemovedEvent
}

export type DeskEventName = keyof DeskEvents

export type Unsubscribe = () => void

/** The live channel of one desk. The SignalR implementation is in signalr-desk-connection.ts. */
export type DeskConnection = {
  /** Connects and keeps reconnecting until stop() is called. */
  start(): void
  stop(): Promise<void>
  on<E extends DeskEventName>(event: E, handler: (payload: DeskEvents[E]) => void): Unsubscribe
  onStatusChange(handler: (status: ConnectionStatus) => void): Unsubscribe
}

export type CreateDeskConnection = (options: { getToken: () => string | undefined }) => DeskConnection
