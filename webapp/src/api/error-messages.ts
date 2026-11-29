// One table for every problem+json `code` in contracts/staff-api.md (design.md, decision 9).
// A new code gets a row here; the message says what happened and what the clerk can do.

export const errorMessages = {
  invalid_credentials: 'Pogrešno korisničko ime ili lozinka.',
  not_implemented: 'Ova mogućnost još nije dostupna na serveru.',
  invalid_request: 'Zahtev nije potpun. Proveri unete podatke i pokušaj ponovo.',

  submission_not_found: 'Podnesak više ne postoji: već je odštampan, odbačen ili je istekao.',
  document_not_found: 'Dokument više ne postoji.',
  document_failed: 'Dokument nije napravljen. Pokušaj ponovo da ga napraviš.',
  not_printable: 'Odbijen podnesak se ne štampa; odbaci ga.',

  unsupported_file: 'Fajl nije PDF. Otpremi PDF obrazac sa poljima za popunjavanje.',
  file_too_large: 'Fajl je veći od 10 MB.',
  unreadable_file: 'PDF je oštećen ili nema polja za popunjavanje (AcroForm).',
  analyzer_unavailable: 'Analizator obrazaca trenutno ne radi; obrazac nije sačuvan. Pokušaj ponovo malo kasnije.',
  invalid_mapping: 'Mapiranje nije ispravno. Ispravi označena polja.',
  template_not_found: 'Obrazac ne postoji ili pripada drugoj ustanovi.',
  template_in_use: 'Obrazac je jedini u nekom procesu; prvo izmeni ili obriši te procese.',

  process_needs_template: 'Proces mora imati bar jedan obrazac.',
  template_not_confirmed: 'Proces može da koristi samo obrasce sa potvrđenim mapiranjem.',
  field_conflict: 'Isti podatak se u izabranim obrascima traži u različitim oblicima.',
  process_name_taken: 'Ustanova već ima proces sa tim nazivom. Izaberite drugi naziv.',
} as const satisfies Record<string, string>

export type ErrorCode = keyof typeof errorMessages

export function messageForCode(code: string | undefined): string | undefined {
  if (!code || !Object.hasOwn(errorMessages, code)) return undefined
  // Narrowed by the hasOwn check above.
  return errorMessages[code as ErrorCode]
}
