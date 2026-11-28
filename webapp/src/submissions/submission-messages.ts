import type { ProblemReason, SubmissionValue } from './submission-types'

/** Why a field was rejected, in words the clerk can repeat to the client (contracts/phone-api.md, rules). */
export const problemReasonMessages: Record<ProblemReason, string> = {
  not_requested: 'ovaj proces to polje ne traži',
  required: 'obavezno polje nije popunjeno',
  type: 'vrednost nije u odgovarajućem obliku',
  format: 'neispravan oblik',
  option: 'vrednost nije među ponuđenim opcijama',
}

const documentErrorMessages: Record<string, string> = {
  field_missing_in_template: 'Mapiranje upućuje na polje kog nema u PDF-u. Ispravi mapiranje obrasca, pa pokušaj ponovo.',
}

export function documentErrorMessage(errorCode: string | undefined) {
  return (errorCode && documentErrorMessages[errorCode]) ?? 'Dokument nije napravljen. Pokušaj ponovo.'
}

const isoDatePattern = /^(\d{4})-(\d{2})-(\d{2})$/

/** The value as the clerk should read it; the server's display_value wins when it sends one. */
export function formatSubmissionValue({ value, display_value: displayValue }: Pick<SubmissionValue, 'value' | 'display_value'>) {
  if (displayValue !== undefined) return displayValue
  if (typeof value === 'boolean') return value ? 'Da' : 'Ne'
  if (Array.isArray(value)) return value.map(String).join(', ')
  if (typeof value === 'string') {
    const date = isoDatePattern.exec(value)
    return date ? `${date[3]}.${date[2]}.${date[1]}.` : value
  }
  if (value === null || value === undefined) return '–'
  return String(value)
}
