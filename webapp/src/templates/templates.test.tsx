import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { errorMessages } from '@/api/error-messages'
import { fakeApi, jsonResponse, problemResponse, renderApp } from '@/test/render-app'
import { storeSignedInClerk } from '@/test/signed-in-clerk'
import { confirmedSummary, draftTemplate, summaryOf, testCatalog } from './template-fixtures'
import type { Mapping, MappingField } from './template-types'

const templatePath = `/api/templates/${draftTemplate.id}`
const pdfFile = () => new File(['%PDF-1.7'], 'prijava.pdf', { type: 'application/pdf' })

beforeEach(() => {
  storeSignedInClerk()
  vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:fake'), revokeObjectURL: vi.fn() }))
})
afterEach(() => {
  vi.unstubAllGlobals()
})

describe('template list and upload', () => {
  it('lists templates with their state and process count', async () => {
    renderApp({
      path: '/obrasci',
      fetchFn: fakeApi({ 'GET /api/templates': () => jsonResponse({ templates: [summaryOf(draftTemplate), confirmedSummary] }) }),
    })

    const list = within(await screen.findByRole('list', { name: 'Obrasci ustanove' }))
    expect(list.getByText(draftTemplate.name).closest('li')).toHaveTextContent('Nacrt')
    expect(list.getByText(confirmedSummary.name).closest('li')).toHaveTextContent('Potvrđen')
    expect(list.getByText(confirmedSummary.name).closest('li')).toHaveTextContent('u 1 procesu')
  })

  it('uploads a PDF and opens its proposed mapping', async () => {
    const uploads: FormData[] = []
    const { router } = renderApp({
      path: '/obrasci',
      fetchFn: fakeApi({
        'GET /api/templates': () => jsonResponse({ templates: [] }),
        'POST /api/templates': (init) => {
          if (init?.body instanceof FormData) uploads.push(init.body)
          return jsonResponse(draftTemplate, 201)
        },
        [`GET ${templatePath}`]: () => jsonResponse(draftTemplate),
        [`GET ${templatePath}/file`]: () => new Response('%PDF-1.7', { headers: { 'Content-Type': 'application/pdf' } }),
        'GET /api/catalog': () => jsonResponse(testCatalog),
      }),
    })
    const user = userEvent.setup()

    await user.upload(screen.getByLabelText('PDF fajl'), pdfFile())
    await user.type(screen.getByLabelText(/^Naziv/), 'Prijava za master')
    await user.click(screen.getByRole('button', { name: 'Otpremi i analiziraj' }))

    await waitFor(() => expect(router.state.location.pathname).toBe(`/obrasci/${draftTemplate.id}`))
    expect(uploads[0]?.get('name')).toBe('Prijava za master')
    expect(uploads[0]?.get('file')).toBeInstanceOf(File)
  })

  it.each([
    ['unsupported_file', 400],
    ['file_too_large', 400],
    ['unreadable_file', 422],
    ['analyzer_unavailable', 503],
  ] as const)('explains a rejected upload (%s)', async (code, status) => {
    renderApp({
      path: '/obrasci',
      fetchFn: fakeApi({
        'GET /api/templates': () => jsonResponse({ templates: [] }),
        'POST /api/templates': () => problemResponse({ status, code }),
      }),
    })
    const user = userEvent.setup()

    await user.upload(screen.getByLabelText('PDF fajl'), pdfFile())
    await user.click(screen.getByRole('button', { name: 'Otpremi i analiziraj' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(errorMessages[code])
  })
})

describe('template deletion', () => {
  it('removes a template from the list', async () => {
    let templates = [summaryOf(draftTemplate)]
    renderApp({
      path: '/obrasci',
      fetchFn: fakeApi({
        'GET /api/templates': () => jsonResponse({ templates }),
        [`DELETE ${templatePath}`]: () => {
          templates = []
          return new Response(null, { status: 204 })
        },
      }),
    })

    await userEvent.click(await screen.findByRole('button', { name: `Obriši obrazac ${draftTemplate.name}` }))

    expect(await screen.findByText(/još nema obrazaca/)).toBeInTheDocument()
  })

  it('refuses to delete the only template of a process and names that process', async () => {
    renderApp({
      path: '/obrasci',
      fetchFn: fakeApi({
        'GET /api/templates': () => jsonResponse({ templates: [confirmedSummary] }),
        [`DELETE /api/templates/${confirmedSummary.id}`]: () =>
          jsonResponse({ title: 'Conflict', status: 409, code: 'template_in_use', processes: [{ id: 'p1', name: 'Upis na master' }] }, 409),
      }),
    })

    await userEvent.click(await screen.findByRole('button', { name: `Obriši obrazac ${confirmedSummary.name}` }))

    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent(errorMessages.template_in_use)
    expect(alert).toHaveTextContent('Upis na master')
  })
})

describe('mapping screen', () => {
  function renderMapping(onPut: (mapping: Mapping) => Response, template = draftTemplate) {
    return renderApp({
      path: `/obrasci/${draftTemplate.id}`,
      fetchFn: fakeApi({
        [`GET ${templatePath}`]: () => jsonResponse(template),
        [`GET ${templatePath}/file`]: () => new Response('%PDF-1.7', { headers: { 'Content-Type': 'application/pdf' } }),
        'GET /api/catalog': () => jsonResponse(testCatalog),
        [`PUT ${templatePath}`]: (init) => {
          const body: { mapping: Mapping } = JSON.parse(String(init?.body))
          return onPut(body.mapping)
        },
      }),
    })
  }

  function fieldRow(label: string) {
    return screen.getByRole('listitem', { name: label })
  }

  it('confirms the analyzer’s automatic date without asking for requiredness', async () => {
    const field: MappingField = {
      id: 'date', label: 'Datum', type: 'date', source: 'auto', auto_value: 'current_date',
      profile_key: null, required: null, placement: { pdf_field_name: 'datum' },
    }
    const template = { ...draftTemplate, mapping: { ...draftTemplate.mapping, fields: [field] } }
    const confirm = vi.fn((mapping: Mapping) => jsonResponse({ ...template, status: 'confirmed', mapping }))
    renderMapping(confirm, template)
    const row = within(await screen.findByRole('listitem', { name: 'Datum' }))
    expect(row.getByLabelText('Izvor')).toHaveValue('auto')
    expect(row.queryByRole('checkbox')).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Potvrdi mapiranje' }))
    expect(await screen.findByText(/Mapiranje je potvrđeno/)).toBeInTheDocument()
    expect(confirm.mock.calls[0]?.[0].fields).toEqual([field])
  })

  it('enables the automatic source only for dates and clears it when leaving that source', async () => {
    const confirm = vi.fn((mapping: Mapping) => jsonResponse({ ...draftTemplate, status: 'confirmed', mapping }))
    renderMapping(confirm)
    const user = userEvent.setup()
    const row = within(await screen.findByRole('listitem', { name: 'Broj predmeta' }))
    const source = row.getByLabelText('Izvor')
    const automatic = row.getByRole('option', { name: 'Današnji datum' })
    expect(automatic).toBeDisabled()
    await user.selectOptions(source, automatic)
    expect(source).toHaveValue('manual')
    await user.selectOptions(row.getByLabelText('Tip'), 'date')
    expect(automatic).toBeEnabled()
    await user.selectOptions(source, automatic)
    expect(source).toHaveValue('auto')
    expect(row.queryByRole('checkbox')).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Potvrdi mapiranje' }))
    await waitFor(() => expect(confirm).toHaveBeenCalledTimes(1))
    expect(confirm.mock.calls[0]?.[0].fields.find(({ id }) => id === 'f3')).toMatchObject({
      source: 'auto', type: 'date', auto_value: 'current_date', required: null,
    })
    await user.selectOptions(source, 'manual')
    await user.click(screen.getByRole('button', { name: 'Potvrdi mapiranje' }))
    await waitFor(() => expect(confirm).toHaveBeenCalledTimes(2))
    expect(confirm.mock.calls[1]?.[0].fields.find(({ id }) => id === 'f3')).toMatchObject({
      source: 'manual', auto_value: null, required: false,
    })
  })

  it('offers only catalog keys and changes the key of a field', async () => {
    const sent: Mapping[] = []
    renderMapping((mapping) => {
      sent.push(mapping)
      return jsonResponse({ ...draftTemplate, status: 'confirmed', mapping })
    })
    const user = userEvent.setup()
    const row = within(await screen.findByRole('listitem', { name: 'Prezime' }))
    const keySelect = row.getByLabelText('Ključ iz kataloga')

    expect(within(keySelect).getAllByRole('option').map((option) => option.getAttribute('value'))).toEqual([
      '',
      'personal.first_name',
      'personal.last_name',
      'personal.date_of_birth',
      'contact.email',
    ])
    await user.selectOptions(keySelect, 'personal.date_of_birth')
    const required = row.getByRole('checkbox', { name: 'Obavezno polje' })
    expect(required).not.toBeChecked()
    await user.click(required)
    await user.click(screen.getByRole('button', { name: 'Potvrdi mapiranje' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    const changed = sent[0]?.fields.find((field) => field.id === 'f2')
    expect(changed).toMatchObject({ profile_key: 'personal.date_of_birth', type: 'date', required: true })
    expect(sent[0]?.fields.find((field) => field.id === 'f3')?.required).toBe(false)
    expect(sent[0]?.fields.find((field) => field.id === 'f1')?.required).toBe(true)
  })

  it('marks a field as not asked from the user', async () => {
    const sent: Mapping[] = []
    renderMapping((mapping) => {
      sent.push(mapping)
      return jsonResponse({ ...draftTemplate, status: 'confirmed', mapping })
    })
    const user = userEvent.setup()
    await screen.findByRole('listitem', { name: 'Broj predmeta' })

    await user.selectOptions(within(fieldRow('Broj predmeta')).getByLabelText('Izvor'), 'ignored')
    await user.click(screen.getByRole('button', { name: 'Potvrdi mapiranje' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0]?.fields.find((field) => field.id === 'f3')).toMatchObject({
      source: 'ignored',
      profile_key: null,
      field_slug: null,
      required: null,
    })
  })

  it('confirms the mapping', async () => {
    renderMapping((mapping) => jsonResponse({ ...draftTemplate, status: 'confirmed', updated_at: '2026-11-29T08:00:00Z', mapping }))
    const user = userEvent.setup()
    await screen.findByRole('listitem', { name: 'Ime' })

    await user.click(screen.getByRole('button', { name: 'Potvrdi mapiranje' }))

    expect(await screen.findByText(/Mapiranje je potvrđeno/)).toBeInTheDocument()
    expect(screen.getByText('Potvrđen')).toBeInTheDocument()
  })

  it('goes back to the top and shows a notice after the mapping is saved', async () => {
    const scrollTo = vi.spyOn(window, 'scrollTo')
    renderMapping((mapping) => jsonResponse({ ...draftTemplate, status: 'confirmed', updated_at: '2026-11-29T08:00:00Z', mapping }))
    const user = userEvent.setup()
    await screen.findByRole('listitem', { name: 'Ime' })

    await user.click(screen.getByRole('button', { name: 'Potvrdi mapiranje' }))

    const notices = await screen.findByRole('region', { name: 'Obaveštenja' })
    expect(await within(notices).findByRole('status')).toHaveTextContent('Mapiranje je sačuvano')
    expect(scrollTo).toHaveBeenCalledWith(expect.objectContaining({ top: 0 }))
    await user.click(within(notices).getByRole('button', { name: 'Zatvori obaveštenje' }))
    expect(within(notices).queryByRole('status')).not.toBeInTheDocument()
  })

  it('lists rejected fields as links and the notice takes the clerk to the first one', async () => {
    renderMapping(() =>
      jsonResponse(
        {
          title: 'Unprocessable',
          status: 422,
          code: 'invalid_mapping',
          errors: [{ field_id: 'f2', reason: 'required_undetermined', message: 'Odredi da li je polje obavezno.' }],
        },
        422,
      ),
    )
    const user = userEvent.setup()
    await screen.findByRole('listitem', { name: 'Prezime' })

    await user.click(screen.getByRole('button', { name: 'Potvrdi mapiranje' }))

    const notices = await screen.findByRole('region', { name: 'Obaveštenja' })
    const notice = await within(notices).findByRole('alert')
    expect(notice).toHaveTextContent('Neispravnih polja: 1')
    expect(within(fieldRow('Prezime')).getByRole('alert')).toHaveTextContent('Odredi da li je polje obavezno.')

    await user.click(within(notice).getByRole('button', { name: 'Idi na prvo polje' }))
    expect(fieldRow('Prezime')).toContainElement(document.activeElement as HTMLElement)

    ;(document.activeElement as HTMLElement).blur()
    const list = screen.getByRole('list', { name: 'Neispravna polja' })
    await user.click(within(list).getByRole('link', { name: 'Prezime' }))
    expect(fieldRow('Prezime')).toContainElement(document.activeElement as HTMLElement)
  })

  it('shows an invalid_mapping error next to the field it belongs to', async () => {
    renderMapping(() =>
      jsonResponse({ title: 'Unprocessable', status: 422, code: 'invalid_mapping', errors: [{ field_id: 'f2', reason: 'required_not_set' }] }, 422),
    )
    const user = userEvent.setup()
    await screen.findByRole('listitem', { name: 'Prezime' })

    await user.click(screen.getByRole('button', { name: 'Potvrdi mapiranje' }))

    await waitFor(() => expect(fieldRow('Prezime')).toHaveAttribute('aria-invalid', 'true'))
    expect(within(fieldRow('Prezime')).getByRole('alert')).toHaveTextContent('required_not_set')
    expect(fieldRow('Ime')).not.toHaveAttribute('aria-invalid')
  })
})
