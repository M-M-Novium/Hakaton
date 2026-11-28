import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import { useAuth } from '@/auth'
import { useDeskEvent, type PingEvent } from '@/realtime'

type PingReceipt = { ping_id: string; sent_at: string }

export type ReceivedSignal = {
  pingId: string
  senderName: string
  sentAt: string
  receivedAt: string
}

/** Sends a test signal to this desk and remembers the last one that came back over the live channel. */
export function useTestSignal() {
  const { api } = useAuth()
  const [lastReceived, setLastReceived] = useState<ReceivedSignal>()

  const sendMutation = useMutation({
    mutationFn: () => api.request<PingReceipt>('/api/realtime/ping', { method: 'POST' }),
  })

  useDeskEvent('Ping', (ping: PingEvent) =>
    setLastReceived({
      pingId: ping.ping_id,
      senderName: ping.sender.name,
      sentAt: ping.sent_at,
      receivedAt: new Date().toISOString(),
    }),
  )

  return {
    send: () => sendMutation.mutate(),
    isSending: sendMutation.isPending,
    sendError: sendMutation.error,
    lastReceived,
  }
}
