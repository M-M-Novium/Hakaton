import { describe, expect, it, vi } from 'vitest'
import { jsonResponse } from '@/test/render-app'
import { ApiError, NetworkError, createApiClient, type FetchFn } from './api-client'

function clientWith({ fetchFn, token }: { fetchFn: FetchFn; token?: string }) {
  const onUnauthorized = vi.fn()
  const api = createApiClient({ fetchFn, getToken: () => token, onUnauthorized })
  return { api, onUnauthorized }
}

const unauthorizedFetch: FetchFn = async () => jsonResponse({ title: 'Unauthorized', status: 401 }, 401)

describe('createApiClient', () => {
  it('sends the bearer token on every request', async () => {
    const fetchFn = vi.fn<FetchFn>(async () => jsonResponse({ ok: true }))
    const { api } = clientWith({ fetchFn, token: 'abc' })

    await api.request('/api/auth/me')

    const headers = new Headers(fetchFn.mock.calls[0]?.[1]?.headers)
    expect(headers.get('Authorization')).toBe('Bearer abc')
  })

  it('signs out when the API rejects the token', async () => {
    const { api, onUnauthorized } = clientWith({ fetchFn: unauthorizedFetch, token: 'expired' })

    await expect(api.request('/api/auth/me')).rejects.toBeInstanceOf(ApiError)
    expect(onUnauthorized).toHaveBeenCalledOnce()
  })

  it('does not sign out on a 401 from a request without a token', async () => {
    const { api, onUnauthorized } = clientWith({ fetchFn: unauthorizedFetch })

    await expect(api.request('/api/auth/login', { method: 'POST' })).rejects.toBeInstanceOf(ApiError)
    expect(onUnauthorized).not.toHaveBeenCalled()
  })

  it('exposes the problem+json code of a failed request', async () => {
    const fetchFn: FetchFn = async () =>
      jsonResponse({ title: 'Nije implementirano', status: 501, code: 'not_implemented' }, 501)
    const { api } = clientWith({ fetchFn, token: 'abc' })

    await expect(api.request('/api/submissions')).rejects.toMatchObject({ status: 501, code: 'not_implemented' })
  })

  it('reports an unreachable server as a network error', async () => {
    const fetchFn: FetchFn = async () => {
      throw new TypeError('Failed to fetch')
    }
    const { api } = clientWith({ fetchFn })

    await expect(api.request('/health')).rejects.toBeInstanceOf(NetworkError)
  })
})
