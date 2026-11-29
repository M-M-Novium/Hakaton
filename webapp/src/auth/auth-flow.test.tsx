import { act, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { FetchFn } from '@/api/api-client'
import { fakeApi, jsonResponse, renderApp } from '@/test/render-app'
import type { LoginResponse } from './auth-types'

const demoLogin: LoginResponse = {
  access_token: 'demo-token',
  token_type: 'Bearer',
  expires_at: '2999-01-01T00:00:00Z',
  user: {
    id: '0193f2a4-0000-7000-8000-000000000001',
    username: 'radnik',
    display_name: 'Demo Radnik',
    role: 'clerk',
    institution: { id: '0193f2a4-0000-7000-8000-000000000002', slug: 'fpn', name: 'Fakultet – simulacija' },
    desk: { id: '0193f2a4-0000-7000-8000-000000000003', name: 'Šalter 1' },
  },
}

const acceptingFetch = fakeApi({ 'POST /api/auth/login': () => jsonResponse(demoLogin) })

async function signIn() {
  const user = userEvent.setup()
  await user.type(screen.getByLabelText('Korisničko ime'), 'radnik')
  await user.type(screen.getByLabelText('Lozinka'), 'lozinka')
  await user.click(screen.getByRole('button', { name: 'Prijavi se' }))
  return user
}

describe('staff sign-in', () => {
  it('sends an anonymous visitor of the desk page to the login page', () => {
    const { router } = renderApp({ path: '/', fetchFn: acceptingFetch })

    expect(router.state.location.pathname).toBe('/prijava')
    expect(screen.getByRole('heading', { name: 'Prijava na šalter' })).toBeInTheDocument()
  })

  it('shows the desk workspace after a successful login', async () => {
    renderApp({ path: '/', fetchFn: acceptingFetch })

    await signIn()

    expect(await screen.findByRole('heading', { name: 'Šalter' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Odjavi se' })).toBeInTheDocument()
  })

  it('posts the credentials to the login route', async () => {
    const fetchFn = vi.fn<FetchFn>(acceptingFetch)
    renderApp({ path: '/prijava', fetchFn })

    await signIn()
    await screen.findByRole('heading', { name: 'Šalter' })

    const [path, init] = fetchFn.mock.calls[0] ?? []
    expect(path).toBe('/api/auth/login')
    expect(init?.method).toBe('POST')
    expect(init?.body).toBe(JSON.stringify({ username: 'radnik', password: 'lozinka' }))
  })

  it('shows one message for wrong credentials without saying which part was wrong', async () => {
    const rejectingFetch: FetchFn = async () =>
      jsonResponse({ title: 'Prijava nije uspela', status: 401, code: 'invalid_credentials' }, 401)
    renderApp({ path: '/prijava', fetchFn: rejectingFetch })

    await signIn()

    expect(await screen.findByRole('alert')).toHaveTextContent('Pogrešno korisničko ime ili lozinka.')
    expect(sessionStorage.length).toBe(0)
  })

  it('tells the clerk when the server cannot be reached', async () => {
    const offlineFetch: FetchFn = async () => {
      throw new TypeError('Failed to fetch')
    }
    renderApp({ path: '/prijava', fetchFn: offlineFetch })

    await signIn()

    expect(await screen.findByRole('alert')).toHaveTextContent('Server nije dostupan.')
  })

  it('removes the token and blocks protected pages after logout', async () => {
    const { router } = renderApp({ path: '/', fetchFn: acceptingFetch })
    const user = await signIn()
    await screen.findByRole('heading', { name: 'Šalter' })
    expect(sessionStorage.length).toBe(1)

    await user.click(screen.getByRole('button', { name: 'Odjavi se' }))

    expect(await screen.findByRole('heading', { name: 'Prijava na šalter' })).toBeInTheDocument()
    expect(sessionStorage.length).toBe(0)
    await act(() => router.navigate('/'))
    await waitFor(() => expect(router.state.location.pathname).toBe('/prijava'))
  })

  it('treats a stored but expired token as signed out', () => {
    sessionStorage.setItem(
      'tapni.session',
      JSON.stringify({ accessToken: 'old', expiresAt: '2000-01-01T00:00:00Z', user: demoLogin.user }),
    )

    const { router } = renderApp({ path: '/', fetchFn: acceptingFetch })

    expect(router.state.location.pathname).toBe('/prijava')
    expect(sessionStorage.length).toBe(0)
  })
})
