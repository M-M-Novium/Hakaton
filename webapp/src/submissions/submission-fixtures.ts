// Examples from contracts/staff-api.md ("Podnesci"); fictional data only.
import type { SubmissionDetail, SubmissionSummary } from './submission-types'

export const receivedSummary: SubmissionSummary = {
  submission_id: '0193f2a5-2c10-7b4d-8e53-6f7081920314',
  desk_id: '0193f2a4-6a00-7c55-8a10-1b2c3d4e5f60',
  status: 'received',
  process: { id: '0193f2a4-8a00-7c10-9e00-112233445566', name: 'Upis na master' },
  received_at: '2026-11-29T09:02:41.118Z',
  document_count: 2,
  failed_document_count: 1,
}

export const rejectedSummary: SubmissionSummary = {
  ...receivedSummary,
  submission_id: '0193f2a5-3d20-7b4d-8e53-6f7081920999',
  status: 'rejected',
  process: { id: '0193f2a4-8a10-7c10-9e00-112233445577', name: 'Zahtev za potvrdu o studiranju' },
  received_at: '2026-11-29T09:05:00.000Z',
  document_count: 0,
  failed_document_count: 0,
}

export const receivedDetail: SubmissionDetail = {
  submission_id: receivedSummary.submission_id,
  status: 'received',
  process: receivedSummary.process,
  received_at: receivedSummary.received_at,
  delete_after: '2026-11-30T09:02:41.118Z',
  values: [
    { key: 'personal.first_name', label: 'Ime', type: 'text', value: 'Đorđe' },
    { key: 'personal.date_of_birth', label: 'Datum rođenja', type: 'date', value: '2002-05-15' },
    {
      key: 'custom.fpn.studijski_program',
      label: 'Studijski program',
      type: 'select',
      value: 'softversko_inzenjerstvo',
      display_value: 'Softversko inženjerstvo',
    },
    {
      key: 'custom.fpn.saglasnost_obrada',
      label: 'Saglasan/saglasna sam sa obradom podataka u svrhu upisa',
      type: 'boolean',
      value: true,
      display_value: 'Da',
    },
  ],
  problems: [],
  documents: [
    { template_id: '0193f2a4-8b00-7d20-8f00-aabbccddeeff', name: 'Prijava za upis na master akademske studije', status: 'ready' },
    {
      template_id: '0193f2a4-8b10-7d30-8f10-bbccddeeff00',
      name: 'Izjava uz upis',
      status: 'failed',
      error_code: 'field_missing_in_template',
    },
  ],
}

export const rejectedDetail: SubmissionDetail = {
  submission_id: rejectedSummary.submission_id,
  status: 'rejected',
  process: rejectedSummary.process,
  received_at: rejectedSummary.received_at,
  delete_after: '2026-11-30T09:05:00.000Z',
  values: [],
  problems: [
    { key: 'custom.fpn.svrha', label: 'Dodatno polje', reason: 'not_requested' },
    { key: 'contact.email', label: 'E-pošta', reason: 'required' },
    { key: 'personal.date_of_birth', label: 'Datum rođenja', reason: 'type' },
    { key: 'personal.jmbg', label: 'JMBG', reason: 'format' },
    { key: 'custom.fpn.studijski_program', label: 'Studijski program', reason: 'option' },
  ],
  documents: [],
}
