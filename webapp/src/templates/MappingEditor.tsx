import { useState, type FormEvent } from 'react'
import { describeError } from '@/api/describe-error'
import type { Catalog } from '@/catalog'
import { focusElement } from '@/toast'
import { MappingFieldRow } from './MappingFieldRow'
import { mappingErrorsOf, mappingFieldElementId } from './template-problems'
import type { Mapping, MappingField, Template } from './template-types'

type MappingEditorProps = {
  template: Template
  catalog: Catalog
  onConfirm: (change: { name: string; mapping: Mapping }) => void
  isSaving: boolean
  saveError: Error | null
  onReanalyze: () => void
  isReanalyzing: boolean
  reanalyzeError: Error | null
}

/** The clerk's working copy of a mapping; only "Potvrdi mapiranje" sends it (and confirms the template). */
export function MappingEditor({
  template,
  catalog,
  onConfirm,
  isSaving,
  saveError,
  onReanalyze,
  isReanalyzing,
  reanalyzeError,
}: MappingEditorProps) {
  const [name, setName] = useState(template.name)
  const [fields, setFields] = useState(template.mapping.fields)
  const fieldErrors = mappingErrorsOf(saveError)
  const errorsByField = new Map(fieldErrors.map((error) => [error.field_id, error]))
  const hasFieldErrors = errorsByField.size > 0
  const labelOf = (fieldId: string) => fields.find((field) => field.id === fieldId)?.label || fieldId

  function handleFieldChange(changed: MappingField) {
    setFields((current) => current.map((field) => (field.id === changed.id ? changed : field)))
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const confirmedFields = fields.map((field) => ({
      ...field,
      required: field.source === 'profile' || field.source === 'manual' ? field.required ?? false : null,
    }))
    onConfirm({ name: name.trim(), mapping: { ...template.mapping, fields: confirmedFields } })
  }

  return (
    <form onSubmit={handleSubmit} aria-labelledby="mapping-title" className="flex min-w-0 flex-col gap-4 rounded-2xl border border-border bg-card p-4 sm:p-5">
      <h2 id="mapping-title" className="text-xl font-semibold tracking-tight">Mapiranje polja</h2>
      <label className="flex flex-col gap-1 text-sm font-medium">
        Naziv obrasca
        <input
          value={name}
          required
          onChange={(event) => setName(event.target.value)}
          className="rounded-md border border-border bg-background px-3 py-2 font-normal"
        />
      </label>

      <ul aria-label="Polja obrasca" className="flex flex-col gap-3">
        {fields.map((field) => (
          <MappingFieldRow
            key={field.id}
            field={field}
            catalog={catalog}
            errorReason={errorsByField.get(field.id)?.reason}
            errorMessage={errorsByField.get(field.id)?.message}
            onChange={handleFieldChange}
          />
        ))}
      </ul>
      {fields.length === 0 && <p className="text-sm text-muted-foreground">Analiza nije našla polja u ovom PDF-u.</p>}

      {saveError && (
        <div role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
          <p>
            {describeError(saveError)}
            {hasFieldErrors && ` Neispravnih polja: ${errorsByField.size}.`}
          </p>
          {hasFieldErrors && (
            <ul aria-label="Neispravna polja" className="mt-2 flex flex-col gap-1">
              {[...errorsByField.values()].map((error) => (
                <li key={error.field_id}>
                  <a
                    href={`#${mappingFieldElementId(error.field_id)}`}
                    onClick={(event) => {
                      event.preventDefault()
                      focusElement(mappingFieldElementId(error.field_id))
                    }}
                    className="font-medium underline underline-offset-2 hover:no-underline"
                  >
                    {labelOf(error.field_id)}
                  </a>
                  {error.message ? `: ${error.message}` : ` (${error.reason})`}
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
      {reanalyzeError && (
        <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
          {describeError(reanalyzeError)}
        </p>
      )}

      <div className="flex flex-wrap gap-2">
        <button
          type="submit"
          disabled={isSaving}
          className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:bg-primary/90 disabled:opacity-60"
        >
          {isSaving ? 'Čuvanje…' : 'Potvrdi mapiranje'}
        </button>
        <button
          type="button"
          onClick={onReanalyze}
          disabled={isReanalyzing}
          className="rounded-md border border-border bg-card px-4 py-2 text-sm font-medium hover:bg-muted disabled:opacity-60"
        >
          {isReanalyzing ? 'Analiza…' : 'Ponovo analiziraj (odbacuje izmene)'}
        </button>
      </div>
    </form>
  )
}
