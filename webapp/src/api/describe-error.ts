import { ApiError, NetworkError } from './api-client'

/** A Serbian message for a failed API call, for places without a more specific message. */
export function describeError(error: Error) {
  if (error instanceof NetworkError) return 'Server nije dostupan. Proveri vezu i pokušaj ponovo.'
  if (error instanceof ApiError && error.code === 'not_implemented') return 'Ova mogućnost još nije dostupna na serveru.'
  if (error instanceof ApiError && error.detail) return error.detail
  if (error instanceof ApiError) return `${error.message} (HTTP ${error.status})`
  return 'Došlo je do neočekivane greške.'
}
