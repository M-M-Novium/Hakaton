export type FetchFn = (input: string, init?: RequestInit) => Promise<Response>

/** A failed API call. `code` is the machine-readable code from problem+json (contracts/schemas/problem.schema.json). */
export class ApiError extends Error {
  readonly status: number
  readonly code: string | undefined
  readonly detail: string | undefined
  /** The whole problem+json body, for codes that carry extra data (errors, processes, keys…). */
  readonly problem: Record<string, unknown>

  constructor({
    status,
    code,
    title,
    detail,
    problem = {},
  }: {
    status: number
    code?: string
    title: string
    detail?: string
    problem?: Record<string, unknown>
  }) {
    super(title)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.detail = detail
    this.problem = problem
  }
}

/** The server could not be reached at all (network down, API not running). */
export class NetworkError extends Error {
  constructor(cause: unknown) {
    super('Server nije dostupan.', { cause })
    this.name = 'NetworkError'
  }
}

export type RequestOptions = {
  /** Error statuses whose JSON body is a regular answer, e.g. 503 from /health when the database is down. */
  acceptStatuses?: number[]
}

export type ApiClient = {
  request<T>(path: string, init?: RequestInit, options?: RequestOptions): Promise<T>
  /** Downloads a file (e.g. a filled PDF) with the clerk's token; errors are ApiError like request(). */
  requestBlob(path: string): Promise<Blob>
}

type ApiClientOptions = {
  fetchFn: FetchFn
  getToken: () => string | undefined
  /** Called when a request that carried a token is rejected with 401 (token expired or revoked). */
  onUnauthorized: () => void
}

export function createApiClient({ fetchFn, getToken, onUnauthorized }: ApiClientOptions): ApiClient {
  async function send({ path, init, accept }: { path: string; init: RequestInit; accept: string }) {
    const token = getToken()
    const headers = new Headers(init.headers)
    headers.set('Accept', accept)
    if (init.body !== undefined && !(init.body instanceof FormData)) {
      headers.set('Content-Type', 'application/json')
    }
    if (token) headers.set('Authorization', `Bearer ${token}`)

    const response = await sendRequest(fetchFn, path, { ...init, headers })
    if (response.status === 401 && token) onUnauthorized()
    return response
  }

  return {
    async request<T>(path: string, init: RequestInit = {}, { acceptStatuses = [] }: RequestOptions = {}) {
      const response = await send({ path, init, accept: 'application/json' })

      const isAccepted = response.ok || acceptStatuses.includes(response.status)
      if (!isAccepted) throw await toApiError(response)
      if (response.status === 204) return undefined as T

      // The API contract guarantees the JSON shape; callers declare it through T.
      return (await response.json()) as T
    },

    async requestBlob(path: string) {
      const response = await send({ path, init: {}, accept: 'application/pdf, application/problem+json' })
      if (!response.ok) throw await toApiError(response)
      return response.blob()
    },
  }
}

async function sendRequest(fetchFn: FetchFn, path: string, init: RequestInit) {
  try {
    return await fetchFn(path, init)
  } catch (err) {
    throw new NetworkError(err)
  }
}

async function toApiError(response: Response) {
  const fallbackTitle = `HTTP ${response.status}`
  const problem = await readProblem(response)

  return new ApiError({
    status: response.status,
    code: typeof problem.code === 'string' ? problem.code : undefined,
    title: typeof problem.title === 'string' ? problem.title : fallbackTitle,
    detail: typeof problem.detail === 'string' ? problem.detail : undefined,
    problem,
  })
}

async function readProblem(response: Response): Promise<Record<string, unknown>> {
  const contentType = response.headers.get('Content-Type') ?? ''
  if (!contentType.includes('json')) return {}

  try {
    const body: unknown = await response.json()
    return typeof body === 'object' && body !== null ? { ...body } : {}
  } catch {
    // A malformed error body still produces a usable ApiError from the status code.
    return {}
  }
}
