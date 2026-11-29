import { act, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it } from 'vitest'
import { createFakeDeskConnection } from '@/test/fake-desk-connection'
import { fakeApi, renderApp } from '@/test/render-app'
import { storeSignedInClerk } from '@/test/signed-in-clerk'

const unusedFetch = fakeApi({})

describe('live connection status', () => {
  beforeEach(storeSignedInClerk)

  it('opens the desk channel with the clerk token', () => {
    const fake = createFakeDeskConnection()
    renderApp({ path: '/', fetchFn: unusedFetch, createConnection: fake.create })

    expect(fake.isStarted).toBe(true)
    expect(fake.tokens).toEqual(['desk-token'])
  })

  it('shows connected, then the outage, then connected again without a reload', () => {
    const fake = createFakeDeskConnection()
    renderApp({ path: '/stanje', fetchFn: unusedFetch, createConnection: fake.create })
    const connection = within(screen.getByRole('region', { name: 'Veza uživo sa šalterom' }))
    expect(connection.getByRole('status')).toHaveTextContent('Povezivanje…')

    act(() => fake.setStatus('connected'))
    expect(connection.getByRole('status')).toHaveTextContent('Uživo povezano')

    act(() => fake.setStatus('reconnecting'))
    expect(connection.getByRole('status')).toHaveTextContent('Veza prekinuta – ponovno povezivanje…')

    act(() => fake.setStatus('connected'))
    expect(connection.getByRole('status')).toHaveTextContent('Uživo povezano')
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
