// Fictional templates and a small catalog in the shapes of contracts/staff-api.md and GET /api/catalog.
import type { Catalog } from '@/catalog'
import type { Template, TemplateSummary } from './template-types'

export const testCatalog: Catalog = {
  version: 1,
  field_types: [
    { type: 'text', status: 'mvp', labels: { lat: 'Tekst', cyr: 'Текст', en: 'Text' }, has_options: false },
    { type: 'date', status: 'mvp', labels: { lat: 'Datum', cyr: 'Датум', en: 'Date' }, has_options: false },
    { type: 'select', status: 'mvp', labels: { lat: 'Izbor jedne opcije', cyr: 'Избор', en: 'Select' }, has_options: true },
    { type: 'signature', status: 'later', labels: { lat: 'Potpis', cyr: 'Потпис', en: 'Signature' }, has_options: false },
  ],
  groups: [
    { id: 'personal', labels: { lat: 'Lični podaci', cyr: 'Лични подаци', en: 'Personal data' } },
    { id: 'contact', labels: { lat: 'Kontakt', cyr: 'Контакт', en: 'Contact' } },
  ],
  profile_keys: [
    { key: 'personal.first_name', type: 'text', labels: { lat: 'Ime', cyr: 'Име', en: 'First name' } },
    { key: 'personal.last_name', type: 'text', labels: { lat: 'Prezime', cyr: 'Презиме', en: 'Surname' } },
    { key: 'personal.date_of_birth', type: 'date', labels: { lat: 'Datum rođenja', cyr: 'Датум рођења', en: 'Date of birth' } },
    { key: 'contact.email', type: 'text', labels: { lat: 'E-pošta', cyr: 'Е-пошта', en: 'E-mail' } },
  ],
}

export const draftTemplate: Template = {
  id: '0193f2a4-8b00-7d20-8f00-aabbccddeeff',
  name: 'Prijava za upis na master akademske studije',
  status: 'draft',
  analyzer_version: 'rules-1',
  created_at: '2026-11-28T21:00:00Z',
  updated_at: '2026-11-28T21:00:00Z',
  process_count: 0,
  mapping: {
    document_type: 'enrollment_application',
    document_name: 'Prijava za upis na master akademske studije',
    analyzer_version: 'rules-1',
    fields: [
      { id: 'f1', label: 'Ime', type: 'text', source: 'profile', profile_key: 'personal.first_name', required: true, placement: { pdf_field_name: 'ime' } },
      { id: 'f2', label: 'Prezime', type: 'text', source: 'profile', profile_key: 'personal.last_name', required: null, placement: { pdf_field_name: 'prezime' } },
      { id: 'f3', label: 'Broj predmeta', type: 'text', source: 'manual', profile_key: null, field_slug: 'broj_predmeta', required: null, placement: { pdf_field_name: 'broj_predmeta' } },
    ],
  },
}

export const confirmedSummary: TemplateSummary = {
  id: '0193f2a4-8b10-7d30-8f10-bbccddeeff00',
  name: 'Izjava uz upis',
  status: 'confirmed',
  analyzer_version: 'rules-1',
  created_at: '2026-11-28T21:00:00Z',
  updated_at: '2026-11-28T21:05:00Z',
  process_count: 1,
}

export function summaryOf({ mapping: _mapping, ...summary }: Template): TemplateSummary {
  return summary
}
