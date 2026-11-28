import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { errorMessages } from '@/api/error-messages'
import { confirmedSummary, draftTemplate, summaryOf } from '@/templates/template-fixtures'
import { fakeApi, jsonResponse, problemResponse, renderApp } from '@/test/render-app'
import { storeSignedInClerk } from '@/test/signed-in-clerk'
import type { ProcessDetail } from './process-types'

// The QR library draws an SVG we cannot read back; capture the value it is asked to encode instead.
const encodedValues: string[] = []
vi.mock('qrcode.react', () => ({
  QRCodeSVG: ({ value, title }: { value: string; title?: string }) => {
    encodedValues.push(value)
    return <svg role="img" aria-label={title} />
  },
}))

const savedProcess: ProcessDetail = {
  id: '0193f2a4-8a00-7c10-9e00-112233445566',
  name: 'Upis na master',
  templates: [{ id: confirmedSummary.id, name: confirmedSummary.name }],
  field_count: 2,
  qr_text: 'tapni://process?v=1&u=http%3A%2F%2F192.168.1.20%3A8080&p=0193f2a4-8a00-7c10-9e00-112233445566',
  created_at: '2026-11-28T21:10:00Z',
  updated_at: '2026-11-28T21:10:00Z',
  fields: [
    { key: 'personal.first_name', type: 'text', label: 'Ime', required: true },
    { key: 'custom.fpn.broj_dosijea', type: 'text', label: 'Broj dosijea', required: false },
  ],
}

const templates = [confirmedSummary, summaryOf(draftTemplate)]

function renderNewProcess(onPost: (body: unknown) => Response) {
  return renderApp({
    path: '/procesi/novi',
    fetchFn: fakeApi({
      'GET /api/templates': () => jsonResponse({ templates }),
      'POST /api/processes': (init) => onPost(JSON.parse(String(init?.body))),
      [`GET /api/processes/${savedProcess.id}`]: () => jsonResponse(savedProcess),
    }),
  })
}

async function fillName(user: ReturnType<typeof userEvent.setup>) {
  await user.type(await screen.findByLabelText('Naziv usluge'), 'Upis na master')
}

describe('process form', () => {
  beforeEach(() => {
    storeSignedInClerk()
    encodedValues.length = 0
  })

  it('saves a process with the chosen templates in order', async () => {
    const posted: unknown[] = []
    const { router } = renderNewProcess((body) => {
      posted.push(body)
      return jsonResponse(savedProcess, 201)
    })
    const user = userEvent.setup()
    await fillName(user)

    await user.click(screen.getByRole('button', { name: `Dodaj: ${draftTemplate.name}` }))
    await user.click(screen.getByRole('button', { name: `Dodaj: ${confirmedSummary.name}` }))
    await user.click(screen.getByRole('button', { name: `Pomeri gore: ${confirmedSummary.name}` }))
    await user.click(screen.getByRole('button', { name: 'Sačuvaj proces' }))

    await waitFor(() => expect(router.state.location.pathname).toBe(`/procesi/${savedProcess.id}`))
    expect(posted[0]).toEqual({ name: 'Upis na master', template_ids: [confirmedSummary.id, draftTemplate.id] })
  })

  it('says a process needs at least one template', async () => {
    renderNewProcess(() => problemResponse({ status: 422, code: 'process_needs_template' }))
    const user = userEvent.setup()
    await fillName(user)

    await user.click(screen.getByRole('button', { name: 'Sačuvaj proces' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(errorMessages.process_needs_template)
  })

  it('says a draft template has to be confirmed first', async () => {
    renderNewProcess(() => problemResponse({ status: 422, code: 'template_not_confirmed' }))
    const user = userEvent.setup()
    await fillName(user)
    await user.click(screen.getByRole('button', { name: `Dodaj: ${draftTemplate.name}` }))

    await user.click(screen.getByRole('button', { name: 'Sačuvaj proces' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(errorMessages.template_not_confirmed)
  })

  it('names the fields whose types conflict between templates', async () => {
    renderNewProcess(() => jsonResponse({ title: 'Conflict', status: 409, code: 'field_conflict', keys: ['personal.date_of_birth'] }, 409))
    const user = userEvent.setup()
    await fillName(user)
    await user.click(screen.getByRole('button', { name: `Dodaj: ${confirmedSummary.name}` }))

    await user.click(screen.getByRole('button', { name: 'Sačuvaj proces' }))

    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent(errorMessages.field_conflict)
    expect(alert).toHaveTextContent('personal.date_of_birth')
  })
})

describe('process view and QR code', () => {
  beforeEach(() => {
    storeSignedInClerk()
    encodedValues.length = 0
  })

  it('lists the fields and encodes exactly the qr_text from the server', async () => {
    renderApp({ path: `/procesi/${savedProcess.id}`, fetchFn: fakeApi({ [`GET /api/processes/${savedProcess.id}`]: () => jsonResponse(savedProcess) }) })

    const fields = await screen.findByRole('region', { name: /Polja koja se traže/ })
    expect(within(fields).getByText('Broj dosijea').closest('li')).toHaveTextContent('nije obavezno')
    expect(screen.getByRole('img', { name: 'QR kod procesa Upis na master' })).toBeInTheDocument()
    expect(new Set(encodedValues)).toEqual(new Set([savedProcess.qr_text]))
  })

  it('prints the QR code with the process and institution name', async () => {
    renderApp({ path: `/procesi/${savedProcess.id}/stampa`, fetchFn: fakeApi({ [`GET /api/processes/${savedProcess.id}`]: () => jsonResponse(savedProcess) }) })
    const print = vi.spyOn(window, 'print').mockImplementation(() => {})

    expect(await screen.findByRole('heading', { name: 'Upis na master' })).toBeInTheDocument()
    expect(screen.getByText('Fakultet – simulacija')).toBeInTheDocument()
    expect(new Set(encodedValues)).toEqual(new Set([savedProcess.qr_text]))

    await userEvent.click(screen.getByRole('button', { name: 'Štampaj' }))
    expect(print).toHaveBeenCalledOnce()
  })
})
