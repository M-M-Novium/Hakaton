import { ApiError } from '@/api/api-client'
import type { MappingError } from './template-types'

/** `errors: [{field_id, reason}]` from a 422 invalid_mapping (contracts/staff-api.md). */
export function mappingErrorsOf(error: Error | null): MappingError[] {
  if (!(error instanceof ApiError) || error.code !== 'invalid_mapping') return []
  const { errors } = error.problem
  if (!Array.isArray(errors)) return []
  return errors.filter(isMappingError)
}

/** `processes: [{id, name}]` from a 409 template_in_use. */
export function processesUsingTemplate(error: Error | null): { id: string; name: string }[] {
  if (!(error instanceof ApiError) || error.code !== 'template_in_use') return []
  const { processes } = error.problem
  if (!Array.isArray(processes)) return []
  return processes.filter(isNamedItem)
}

function isMappingError(value: unknown): value is MappingError {
  return typeof value === 'object' && value !== null && 'field_id' in value && typeof value.field_id === 'string' && 'reason' in value && typeof value.reason === 'string'
}

function isNamedItem(value: unknown): value is { id: string; name: string } {
  return typeof value === 'object' && value !== null && 'id' in value && typeof value.id === 'string' && 'name' in value && typeof value.name === 'string'
}

/** Id of a field's row in the mapping editor, for links from the list of errors and from a notice. */
export function mappingFieldElementId(fieldId: string) {
  return `mapping-field-${fieldId}`
}

/** Builds the stable slug a manual field is stored under (custom.<institution>.<slug>). */
export function slugify(text: string) {
  const slug = text
    .toLowerCase()
    .replaceAll('đ', 'dj')
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .replace(/[^a-z0-9]+/g, '_')
    .replace(/^_+|_+$/g, '')
  if (!slug) return 'polje'
  return /^[a-z]/.test(slug) ? slug : `polje_${slug}`
}
