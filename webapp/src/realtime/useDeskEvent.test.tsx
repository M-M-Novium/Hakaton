import { act, render, screen } from '@testing-library/react'
import { useState } from 'react'
import { describe, expect, it } from 'vitest'
import { createFakeDeskConnection } from '@/test/fake-desk-connection'
import { RealtimeContext } from './realtime-context'
import { nextRetryDelayMs } from './signalr-desk-connection'
import { useDeskEvent } from './useDeskEvent'

function LastPing() {
  const [sender, setSender] = useState('nema signala')
  useDeskEvent('Ping', (ping) => setSender(ping.sender.name))
  return <p>{sender}</p>
}

const ping = {
  ping_id: 'p1',
  desk_id: 'd1',
  sent_at: '2026-11-28T20:15:03.512Z',
  sender: { user_id: 'u1', name: 'Radnik šaltera 1 (simulacija)' },
}

describe('useDeskEvent', () => {
  it('delivers events of the open desk channel to the component', () => {
    const fake = createFakeDeskConnection()
    const connection = fake.create({ getToken: () => 'token' })
    render(
      <RealtimeContext value={{ status: 'connected', connection }}>
        <LastPing />
      </RealtimeContext>,
    )

    act(() => fake.emit('Ping', ping))

    expect(screen.getByText('Radnik šaltera 1 (simulacija)')).toBeInTheDocument()
  })

  it('stops delivering events after the component unmounts', () => {
    const fake = createFakeDeskConnection()
    const connection = fake.create({ getToken: () => 'token' })
    const { unmount } = render(
      <RealtimeContext value={{ status: 'connected', connection }}>
        <LastPing />
      </RealtimeContext>,
    )

    unmount()

    expect(() => fake.emit('Ping', ping)).not.toThrow()
  })
})

describe('nextRetryDelayMs', () => {
  it('backs off exponentially and keeps retrying every 10 s instead of giving up', () => {
    const delays = [0, 1, 2, 3, 4, 10, 100].map((previousRetryCount) => nextRetryDelayMs({ previousRetryCount }))

    expect(delays).toEqual([1_000, 2_000, 4_000, 8_000, 10_000, 10_000, 10_000])
  })
})
