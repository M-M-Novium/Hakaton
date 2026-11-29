import { describe, expect, it } from 'vitest'
import { ApiError, NetworkError } from './api-client'
import { describeError } from './describe-error'
import { errorMessages, messageForCode } from './error-messages'
import staffApi from '../../../contracts/staff-api.md?raw'

// The contract is the source of truth for codes; this reads it so a new code without a message fails here.
const codeCell = /\|\s*`\d{3}`\s*\|\s*`([a-z][a-z0-9_]*)`\s*\|/g
const contractCodes = [...staffApi.matchAll(codeCell)].map((match) => match[1])
const inlineCodes = ['submission_not_found', 'document_not_found', 'document_failed', 'not_printable', 'invalid_mapping', 'template_in_use']

describe('error message table', () => {
  it('finds the codes in contracts/staff-api.md', () => {
    expect(contractCodes).toContain('invalid_credentials')
    expect(contractCodes).toContain('unsupported_file')
  })

  it.each([...new Set([...contractCodes, ...inlineCodes])])('has a Serbian message for %s', (code) => {
    expect(messageForCode(code)).toMatch(/\S/)
  })

  it('has no two codes with the same message', () => {
    const messages = Object.values(errorMessages)
    expect(new Set(messages).size).toBe(messages.length)
  })

  it('prefers the table over the server text and falls back to the server text for unknown codes', () => {
    const known = new ApiError({ status: 404, code: 'submission_not_found', title: 'Not Found', detail: 'Submission not found.' })
    const unknown = new ApiError({ status: 409, code: 'brand_new_code', title: 'Conflict', detail: 'Server explains it.' })

    expect(describeError(known)).toBe(errorMessages.submission_not_found)
    expect(describeError(unknown)).toBe('Server explains it.')
    expect(describeError(new NetworkError(new TypeError('Failed to fetch')))).toMatch('Server nije dostupan')
  })

  it('does not treat inherited object keys as codes', () => {
    expect(messageForCode('toString')).toBeUndefined()
  })
})
