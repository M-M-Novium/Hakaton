import { act, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it } from 'vitest'
import type { FetchFn } from '@/api/api-client'
import { createFakeDeskConnection } from '@/test/fake-desk-connection'
import { renderApp } from '@/test/render-app'

const unusedFetch: FetchFn = async () => {
  throw new Error('no HTTP call expected')
}

function storeSignedInClerk() {
  sessionStorage.setItem(
    'tapni.session',
    JSON.stringify({
      accessToken: 'desk-token',
      expiresAt: '2999-01-01T00:00:00Z',
      user: {
        id: 'u1',
        username: 'radnik',
        display_name: 'Demo Radnik',
        role: 'clerk',
        institution: { id: 'i1', slug: 'fpn', name: 'Fakultet – simulacija' },
        desk: { id: 'd1', name: 'Šalter 1' },
      },
    }),
  )
}

describe('live connection status', () => {
  beforeEach(storeSignedInClerk)

  it('opens the desk channel with the clerk token', () => {
    const fake = createFakeDeskConnection()
    renderApp({ path: '/', fetchFn: unusedFetch, createConnection: fake.create })

    expect(fake.isStarted).toBe(true)
    expect(fake.tokens).toEqual(['desk-token'])
    expect(screen.getByRole('status')).toHaveTextContent('Povezivanje…')
  })

  it('shows connected, then the outage, then connected again without a reload', () => {
    const fake = createFakeDeskConnection()
    renderApp({ path: '/', fetchFn: unusedFetch, createConnection: fake.create })

    act(() => fake.setStatus('connected'))
    expect(screen.getByRole('status')).toHaveTextContent('Uživo povezano')

    act(() => fake.setStatus('reconnecting'))
    expect(screen.getByRole('status')).toHaveTextContent('Veza prekinuta – ponovno povezivanje…')

    act(() => fake.setStatus('connected'))
    expect(screen.getByRole('status')).toHaveTextContent('Uživo povezano')
  })

  it('closes the desk channel on logout', async () => {
    const fake = createFakeDeskConnection()
    renderApp({ path: '/', fetchFn: unusedFetch, createConnection: fake.create })
    act(() => fake.setStatus('connected'))

    await userEvent.click(screen.getByRole('button', { name: 'Odjavi se' }))

    expect(fake.isStarted).toBe(false)
  })

  it('does not open a channel for an anonymous visitor', () => {
    sessionStorage.clear()
    const fake = createFakeDeskConnection()
    renderApp({ path: '/', fetchFn: unusedFetch, createConnection: fake.create })

    expect(fake.isStarted).toBe(false)
    expect(fake.tokens).toEqual([])
  })
})
