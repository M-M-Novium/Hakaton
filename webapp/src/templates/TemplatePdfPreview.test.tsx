import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { TemplatePdfPreview } from './TemplatePdfPreview'
import type { MappingField } from './template-types'

vi.mock('pdfjs-dist', () => ({
  GlobalWorkerOptions: {},
  getDocument: () => ({
    destroy: async () => {},
    promise: Promise.resolve({
      numPages: 2,
      getPage: async () => ({
        getViewport: ({ scale }: { scale: number }) => ({ width: 200 * scale, height: 400 * scale }),
        render: () => ({ promise: Promise.resolve(), cancel: () => {} }),
      }),
    }),
  }),
}))
vi.mock('pdfjs-dist/build/pdf.worker.min.mjs?url', () => ({ default: '/pdf.worker.mjs' }))

it('shows segments and option locations over their respective PDF pages', async () => {
  const date: MappingField = {
    id: 'date', label: 'Datum', type: 'date', source: 'auto', auto_value: 'current_date',
    profile_key: null, required: null,
    placement: { page: 0, rect: [20, 40, 120, 60], segments: [[20, 40, 40, 60], [50, 40, 70, 60], [80, 40, 120, 60]] },
  }
  const choice: MappingField = {
    id: 'choice', label: 'Izbor', type: 'choice', source: 'manual', profile_key: null, required: false,
    placement: { page: 1, rect: [20, 60, 60, 80] },
    options: [{ value: 'yes', label: 'Da', rect: [20, 60, 40, 80] }],
  }
  render(<TemplatePdfPreview blob={new Blob(['%PDF-1.7'])} title="Obrazac" fields={[date, choice]} />)

  expect(await screen.findByTitle('Datum · deo 1')).toHaveStyle({ left: '10%', top: '10%', width: '10%', height: '5%' })
  expect(screen.getByTitle('Datum · deo 3')).toBeInTheDocument()
  expect(screen.queryByTitle('Izbor · Da')).not.toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Sledeća' }))
  expect(await screen.findByTitle('Izbor · Da')).toHaveStyle({ left: '10%', top: '15%' })
  expect(screen.queryByTitle('Datum · deo 1')).not.toBeInTheDocument()
})
