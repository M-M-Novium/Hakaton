import { act, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FetchFn } from '@/api/api-client'
import type { HealthReport } from '@/system'
import { createFakeDeskConnection } from '@/test/fake-desk-connection'
import { jsonResponse, renderApp } from '@/test/render-app'
import { storeSignedInClerk } from '@/test/signed-in-clerk'

const healthyReport: HealthReport = {
  status: 'healthy',
  checked_at: '2026-11-28T20:15:03Z',
  components: {
    api: { status: 'up', version: '0.1.0', catalog_keys: 42 },
    database: { status: 'up' },
    analyzer: { status: 'up', version: 'rules-1', catalog_keys: 42 },
  },
}

function routeFetch(routes: Record<string, () => Response>): FetchFn {
  return async (path) => {
    const respond = routes[path]
    if (!respond) throw new Error(`unexpected request to ${path}`)
    return respond()
  }
}

describe('desk page', () => {
  beforeEach(storeSignedInClerk)

  it('shows the test signal once it comes back over the live channel', async () => {
    const fake = createFakeDeskConnection()
    const fetchFn = vi.fn(
      routeFetch({ '/api/realtime/ping': () => jsonResponse({ ping_id: 'p1', sent_at: '2026-11-28T20:15:03Z' }) }),
    )
    renderApp({ path: '/', fetchFn, createConnection: fake.create })
    act(() => fake.setStatus('connected'))

    await userEvent.click(screen.getByRole('button', { name: 'Pošalji probni signal' }))
    act(() =>
      fake.emit('Ping', {
        ping_id: 'p1',
        desk_id: 'd1',
        sent_at: '2026-11-28T20:15:03Z',
        sender: { user_id: 'u1', name: 'Demo Radnik' },
      }),
    )

    expect(fetchFn).toHaveBeenCalledWith('/api/realtime/ping', expect.objectContaining({ method: 'POST' }))
    expect(screen.getByText(/Signal primljen u .* \(poslao: Demo Radnik/)).toBeInTheDocument()
  })

  it('does not offer the test signal while the live channel is down', () => {
    const fake = createFakeDeskConnection()
    renderApp({ path: '/', fetchFn: routeFetch({}), createConnection: fake.create })

    act(() => fake.setStatus('reconnecting'))

    expect(screen.getByRole('button', { name: 'Pošalji probni signal' })).toBeDisabled()
  })
})

describe('system status page', () => {
  beforeEach(storeSignedInClerk)

  it('reports API, database and analyzer separately', async () => {
    renderApp({ path: '/stanje', fetchFn: routeFetch({ '/health': () => jsonResponse(healthyReport) }) })

    const list = within(await screen.findByRole('region', { name: 'Komponente servera' }))
    expect(list.getByText('API').closest('li')).toHaveTextContent('Radi')
    expect(list.getByText('Baza').closest('li')).toHaveTextContent('Radi')
    expect(list.getByText('Analizator obrazaca').closest('li')).toHaveTextContent('Radi')
  })

  it('shows the report the API sends with 503 when the database is down', async () => {
    const databaseDown: HealthReport = {
      ...healthyReport,
      status: 'unhealthy',
      components: { ...healthyReport.components, database: { status: 'down' } },
    }
    renderApp({ path: '/stanje', fetchFn: routeFetch({ '/health': () => jsonResponse(databaseDown, 503) }) })

    const list = within(await screen.findByRole('region', { name: 'Komponente servera' }))
    expect(list.getByText('Baza').closest('li')).toHaveTextContent('Ne radi')
    expect(list.getByText('API').closest('li')).toHaveTextContent('Radi')
  })

  it('says so when the server cannot be reached', async () => {
    const offline: FetchFn = async () => {
      throw new TypeError('Failed to fetch')
    }
    renderApp({ path: '/stanje', fetchFn: offline })

    expect(await screen.findByRole('alert', {}, { timeout: 3_000 })).toHaveTextContent('Server nije dostupan.')
  })
})

describe('navigation', () => {
  beforeEach(storeSignedInClerk)

  it('lets the clerk move between desk, templates, processes and system status', async () => {
    const user = userEvent.setup()
    renderApp({ path: '/', fetchFn: routeFetch({ '/health': () => jsonResponse(healthyReport) }) })
    const nav = within(screen.getByRole('navigation', { name: 'Glavna navigacija' }))

    await user.click(nav.getByRole('link', { name: 'Obrasci' }))
    expect(screen.getByRole('heading', { level: 1, name: 'Obrasci' })).toBeInTheDocument()

    await user.click(nav.getByRole('link', { name: 'Procesi' }))
    expect(screen.getByRole('heading', { level: 1, name: 'Procesi' })).toBeInTheDocument()

    await user.click(nav.getByRole('link', { name: 'Stanje sistema' }))
    expect(screen.getByRole('heading', { level: 1, name: 'Stanje sistema' })).toBeInTheDocument()

    await user.click(nav.getByRole('link', { name: 'Šalter' }))
    expect(screen.getByRole('heading', { level: 1, name: 'Šalter' })).toBeInTheDocument()
  })
})
