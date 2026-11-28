import { ApiError, NetworkError } from './api-client'
import { messageForCode } from './error-messages'

/** A Serbian message for a failed API call: the code table first, then the server's own text. */
export function describeError(error: Error) {
  if (error instanceof NetworkError) return 'Server nije dostupan. Proveri vezu i pokušaj ponovo.'
  if (!(error instanceof ApiError)) return 'Došlo je do neočekivane greške.'

  const knownMessage = messageForCode(error.code)
  if (knownMessage) return knownMessage
  if (error.detail) return error.detail
  return `${error.message} (HTTP ${error.status})`
}
