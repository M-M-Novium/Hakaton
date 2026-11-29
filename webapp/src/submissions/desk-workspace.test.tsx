import { act, fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FetchFn } from '@/api/api-client'
import { createFakeDeskConnection } from '@/test/fake-desk-connection'
import { fakeApi, jsonResponse, problemResponse, renderApp } from '@/test/render-app'
import { storeSignedInClerk } from '@/test/signed-in-clerk'
import { receivedDetail, receivedSummary, rejectedDetail, rejectedSummary } from './submission-fixtures'
import { problemReasonMessages } from './submission-messages'
import { submissionKeys } from './submission-queries'

const receivedPath = `/api/submissions/${receivedSummary.submission_id}`
const rejectedPath = `/api/submissions/${rejectedSummary.submission_id}`
const readyDocument = receivedDetail.documents[0]
const failedDocument = receivedDetail.documents[1]

function listOf(...submissions: (typeof receivedSummary)[]) {
  return () => jsonResponse({ submissions })
}

function queue() {
  return screen.getByRole('region', { name: 'Podnesci na čekanju' })
}

describe('submission list', () => {
  beforeEach(storeSignedInClerk)

  it('says the desk is waiting for a client when nothing is queued', async () => {
    renderApp({ path: '/', fetchFn: fakeApi({}) })

    expect(await within(queue()).findByText(/Čeka se stranka/)).toBeInTheDocument()
  })

  it('adds a new submission as soon as SubmissionReceived arrives, marked as new', async () => {
    const fake = createFakeDeskConnection()
    renderApp({ path: '/', fetchFn: fakeApi({}), createConnection: fake.create })
    await within(queue()).findByText(/Čeka se stranka/)

    act(() => fake.emit('SubmissionReceived', receivedSummary))

    const item = within(queue()).getByRole('link', { name: /Upis na master/ })
    expect(item).toHaveTextContent('Novo')
    expect(screen.getByText('Stigao je nov podnesak: Upis na master.')).toBeInTheDocument()
  })

  it('removes a submission when SubmissionRemoved arrives', async () => {
    const fake = createFakeDeskConnection()
    let waiting = [receivedSummary]
    const fetchFn = fakeApi({ 'GET /api/submissions': () => jsonResponse({ submissions: waiting }) })
    renderApp({ path: '/', fetchFn, createConnection: fake.create })
    await within(queue()).findByRole('link', { name: /Upis na master/ })

    waiting = []
    act(() => fake.emit('SubmissionRemoved', { submission_id: receivedSummary.submission_id, desk_id: 'd1', reason: 'printed' }))

    await waitFor(() => expect(within(queue()).queryByRole('link', { name: /Upis na master/ })).not.toBeInTheDocument())
  })

  it('shows a submission that arrived during an outage once the channel is back', async () => {
    const fake = createFakeDeskConnection()
    let waiting: (typeof receivedSummary)[] = []
    const fetchFn = fakeApi({ 'GET /api/submissions': () => jsonResponse({ submissions: waiting }) })
    renderApp({ path: '/', fetchFn, createConnection: fake.create })
    act(() => fake.setStatus('connected'))
    await within(queue()).findByText(/Čeka se stranka/)

    act(() => fake.setStatus('reconnecting'))
    waiting = [receivedSummary] // arrived while the event could not be delivered
    act(() => fake.setStatus('connected'))

    expect(await within(queue()).findByRole('link', { name: /Upis na master/ })).toBeInTheDocument()
  })

  it('lists submissions that arrived while the workspace was closed', async () => {
    renderApp({ path: '/', fetchFn: fakeApi({ 'GET /api/submissions': listOf(receivedSummary, rejectedSummary) }) })

    expect(await within(queue()).findByRole('link', { name: /Upis na master/ })).toBeInTheDocument()
    expect(within(queue()).getByRole('link', { name: /Zahtev za potvrdu/ })).toHaveTextContent('Odbijen – sporna polja')
  })
})

describe('received submission', () => {
  beforeEach(storeSignedInClerk)

  it('shows each value with its label in readable form', async () => {
    renderApp({ path: `/podnesci/${receivedSummary.submission_id}`, fetchFn: fakeApi({ [`GET ${receivedPath}`]: () => jsonResponse(receivedDetail) }) })

    const values = await screen.findByRole('region', { name: 'Podaci stranke' })
    expect(within(values).getByText('Ime').nextSibling).toHaveTextContent('Đorđe')
    expect(within(values).getByText('Datum rođenja').nextSibling).toHaveTextContent('15.05.2002.')
    expect(within(values).getByText('Studijski program').nextSibling).toHaveTextContent('Softversko inženjerstvo')
    expect(within(values).getByText(/Saglasan/).nextSibling).toHaveTextContent('Da')
  })

  it('marks a failed document and makes it again on retry', async () => {
    const retry = vi.fn(() => jsonResponse({ ...failedDocument, status: 'ready', error_code: undefined }))
    renderApp({
      path: `/podnesci/${receivedSummary.submission_id}`,
      fetchFn: fakeApi({
        [`GET ${receivedPath}`]: () => jsonResponse(receivedDetail),
        [`POST ${receivedPath}/documents/${failedDocument.template_id}/retry`]: retry,
      }),
    })

    const documents = within(await screen.findByRole('list', { name: 'Dokumenti' }))
    const failedRow = documents.getByText('Izjava uz upis').closest('li')
    expect(failedRow).toHaveTextContent('Nije napravljen')
    expect(failedRow).toHaveTextContent('Mapiranje upućuje na polje kog nema u PDF-u')

    await userEvent.click(within(failedRow!).getByRole('button', { name: 'Pokušaj ponovo' }))

    await waitFor(() => expect(documents.getByText('Izjava uz upis').closest('li')).not.toHaveTextContent('Nije napravljen'))
    expect(retry).toHaveBeenCalledOnce()
  })
})

describe('rejected submission', () => {
  beforeEach(storeSignedInClerk)

  it('explains every disputed field in Serbian and shows no values', async () => {
    renderApp({ path: `/podnesci/${rejectedSummary.submission_id}`, fetchFn: fakeApi({ [`GET ${rejectedPath}`]: () => jsonResponse(rejectedDetail) }) })

    const problems = await screen.findByRole('region', { name: 'Podnesak je odbijen' })
    for (const problem of rejectedDetail.problems) {
      expect(problems).toHaveTextContent(`${problem.label}: ${problemReasonMessages[problem.reason]}`)
    }
    expect(screen.getByText('JMBG', { exact: false }).closest('li')).toHaveTextContent('JMBG: neispravan oblik')
    expect(screen.queryByRole('region', { name: 'Podaci stranke' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Odštampano' })).not.toBeInTheDocument()
  })

  it('gives every rejection reason its own message', () => {
    const messages = Object.values(problemReasonMessages)
    expect(new Set(messages).size).toBe(messages.length)
  })

  it('removes the submission from the list after dismissal', async () => {
    let waiting = [rejectedSummary]
    const dismiss = vi.fn(() => {
      waiting = []
      return new Response(null, { status: 204 })
    })
    const { router } = renderApp({
      path: `/podnesci/${rejectedSummary.submission_id}`,
      fetchFn: fakeApi({
        'GET /api/submissions': () => jsonResponse({ submissions: waiting }),
        [`GET ${rejectedPath}`]: () => jsonResponse(rejectedDetail),
        [`DELETE ${rejectedPath}`]: dismiss,
      }),
    })
    const user = userEvent.setup()

    await user.click(await screen.findByRole('button', { name: 'Odbaci podnesak' }))
    await user.click(screen.getByRole('button', { name: 'Da, odbaci' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/'))
    expect(dismiss).toHaveBeenCalledOnce()
    expect(within(queue()).queryByRole('link', { name: /Zahtev za potvrdu/ })).not.toBeInTheDocument()
  })
})

describe('document preview and printing', () => {
  const objectUrl = 'blob:http://localhost/fake-pdf'

  beforeEach(() => {
    storeSignedInClerk()
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: vi.fn(() => objectUrl), revokeObjectURL: vi.fn() }))
  })
  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('downloads the PDF with the token, shows it in a frame and prints that frame', async () => {
    const pdfRequests: RequestInit[] = []
    const fetchFn = fakeApi({
      [`GET ${receivedPath}`]: () => jsonResponse(receivedDetail),
      [`GET ${receivedPath}/documents/${readyDocument.template_id}`]: (init) => {
        pdfRequests.push(init ?? {})
        return new Response('%PDF-1.7', { headers: { 'Content-Type': 'application/pdf' } })
      },
    })
    renderApp({ path: `/podnesci/${receivedSummary.submission_id}`, fetchFn })

    const frame = await screen.findByTitle<HTMLIFrameElement>(readyDocument.name)
    expect(frame.src).toBe(objectUrl)
    expect(new Headers(pdfRequests[0]?.headers).get('Authorization')).toBe('Bearer desk-token')

    const print = vi.spyOn(frame.contentWindow!, 'print').mockImplementation(() => {})
    fireEvent.load(frame)
    await userEvent.click(screen.getByRole('button', { name: 'Štampaj dokument' }))
    expect(print).toHaveBeenCalledOnce()
  })
})

describe('finishing a client', () => {
  beforeEach(storeSignedInClerk)

  it('warns before deleting and removes the submission after "Odštampano"', async () => {
    let waiting = [receivedSummary]
    const printed = vi.fn(() => {
      waiting = []
      return new Response(null, { status: 204 })
    })
    const { router, queryClient } = renderApp({
      path: `/podnesci/${receivedSummary.submission_id}`,
      fetchFn: fakeApi({
        'GET /api/submissions': () => jsonResponse({ submissions: waiting }),
        [`GET ${receivedPath}`]: () => jsonResponse(receivedDetail),
        [`POST ${receivedPath}/printed`]: printed,
      }),
    })
    const user = userEvent.setup()

    await user.click(await screen.findByRole('button', { name: 'Odštampano' }))
    expect(screen.getByRole('alertdialog')).toHaveTextContent('trajno brišu')
    expect(printed).not.toHaveBeenCalled()

    await user.click(screen.getByRole('button', { name: 'Da, odštampano je' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/'))
    expect(printed).toHaveBeenCalledOnce()
    expect(screen.queryByText('Đorđe')).not.toBeInTheDocument()
    expect(queryClient.getQueryData(submissionKeys.detail(receivedSummary.submission_id))).toBeUndefined()
  })

  it('keeps nothing about the client in memory or browser storage after logout', async () => {
    const { queryClient } = renderApp({
      path: `/podnesci/${receivedSummary.submission_id}`,
      fetchFn: fakeApi({
        'GET /api/submissions': listOf(receivedSummary),
        [`GET ${receivedPath}`]: () => jsonResponse(receivedDetail),
      }),
    })
    await screen.findByText('Đorđe')
    expect(sessionStorage.length).toBe(1) // only the token while signed in

    await userEvent.click(screen.getByRole('button', { name: 'Odjavi se' }))

    await screen.findByRole('heading', { name: 'Prijava na šalter' })
    expect(queryClient.getQueryCache().getAll()).toHaveLength(0)
    expect(sessionStorage.length).toBe(0)
    expect(localStorage.length).toBe(0)
  })

  it('sends the clerk back to the list when the submission no longer exists', async () => {
    const fetchFn: FetchFn = fakeApi({
      [`GET ${receivedPath}`]: () => problemResponse({ status: 404, code: 'submission_not_found' }),
    })
    const { router } = renderApp({ path: `/podnesci/${receivedSummary.submission_id}`, fetchFn })

    await waitFor(() => expect(router.state.location.pathname).toBe('/'))
    expect(screen.getByText(/Podnesak više ne postoji/)).toBeInTheDocument()
  })
})
