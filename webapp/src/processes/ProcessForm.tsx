import { useState, type FormEvent } from 'react'
import { describeError } from '@/api/describe-error'
import type { TemplateSummary } from '@/templates'
import type { ProcessInput } from './process-types'
import { conflictingKeys } from './useProcesses'

type ProcessFormProps = {
  initialName: string
  initialTemplateIds: string[]
  templates: TemplateSummary[]
  onSave: (input: ProcessInput) => void
  isSaving: boolean
  error: Error | null
}

/** Name plus an ordered choice of templates; the order is the order documents are shown and printed in. */
export function ProcessForm({ initialName, initialTemplateIds, templates, onSave, isSaving, error }: ProcessFormProps) {
  const [name, setName] = useState(initialName)
  const [selectedIds, setSelectedIds] = useState(initialTemplateIds)
  const templateName = (id: string) => templates.find((template) => template.id === id)?.name ?? id
  const available = templates.filter((template) => !selectedIds.includes(template.id))
  const conflicts = conflictingKeys(error)

  function move(index: number, offset: -1 | 1) {
    setSelectedIds((current) => {
      const target = index + offset
      if (target < 0 || target >= current.length) return current
      const next = [...current]
      ;[next[index], next[target]] = [next[target], next[index]]
      return next
    })
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    onSave({ name: name.trim(), template_ids: selectedIds })
  }

  return (
    <form onSubmit={handleSubmit} aria-label="Proces" className="flex flex-col gap-5">
      <label className="flex flex-col gap-1 text-sm font-medium">
        Naziv usluge
        <input
          value={name}
          required
          onChange={(event) => setName(event.target.value)}
          className="rounded-md border border-border bg-background px-3 py-2 font-normal"
        />
      </label>

      <section aria-labelledby="chosen-title" className="flex flex-col gap-2">
        <h2 id="chosen-title" className="font-semibold">Obrasci u procesu (redosled štampe)</h2>
        {selectedIds.length === 0 && <p className="text-sm text-muted-foreground">Nijedan obrazac nije izabran.</p>}
        <ol aria-label="Izabrani obrasci" className="flex flex-col gap-2">
          {selectedIds.map((id, index) => (
            <li key={id} className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-border bg-card px-3 py-2">
              <span>
                {index + 1}. {templateName(id)}
              </span>
              <span className="flex gap-1">
                <button type="button" onClick={() => move(index, -1)} disabled={index === 0} aria-label={`Pomeri gore: ${templateName(id)}`} className="rounded border border-border px-2 py-0.5 text-sm disabled:opacity-40">↑</button>
                <button type="button" onClick={() => move(index, 1)} disabled={index === selectedIds.length - 1} aria-label={`Pomeri dole: ${templateName(id)}`} className="rounded border border-border px-2 py-0.5 text-sm disabled:opacity-40">↓</button>
                <button type="button" onClick={() => setSelectedIds((current) => current.filter((item) => item !== id))} aria-label={`Ukloni: ${templateName(id)}`} className="rounded border border-border px-2 py-0.5 text-sm">Ukloni</button>
              </span>
            </li>
          ))}
        </ol>
      </section>

      <section aria-labelledby="available-title" className="flex flex-col gap-2">
        <h2 id="available-title" className="font-semibold">Dostupni obrasci</h2>
        {available.length === 0 && <p className="text-sm text-muted-foreground">Nema više obrazaca za dodavanje.</p>}
        <ul className="flex flex-col gap-2">
          {available.map((template) => (
            <li key={template.id} className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-dashed border-border px-3 py-2">
              <span>
                {template.name}
                {template.status === 'draft' && <span className="ml-2 text-sm text-warning">(nacrt – prvo potvrdi mapiranje)</span>}
              </span>
              <button
                type="button"
                onClick={() => setSelectedIds((current) => [...current, template.id])}
                aria-label={`Dodaj: ${template.name}`}
                className="rounded-md border border-border px-3 py-1 text-sm font-medium hover:bg-muted"
              >
                Dodaj
              </button>
            </li>
          ))}
        </ul>
      </section>

      {error && (
        <div role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
          <p>{describeError(error)}</p>
          {conflicts.length > 0 && <p>Sporni podaci: {conflicts.join(', ')}</p>}
        </div>
      )}

      <div>
        <button
          type="submit"
          disabled={isSaving}
          className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:bg-primary/90 disabled:opacity-60"
        >
          {isSaving ? 'Čuvanje…' : 'Sačuvaj proces'}
        </button>
      </div>
    </form>
  )
}
