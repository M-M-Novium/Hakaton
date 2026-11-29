import { useState } from 'react'
import { groupedProfileKeys, mvpFieldTypes, type Catalog } from '@/catalog'
import { mappingFieldElementId, slugify } from './template-problems'
import type { FieldOption, FieldSource, MappingField } from './template-types'

const fieldSources = ['profile', 'manual', 'ignored', 'auto'] as const satisfies readonly FieldSource[]

const sourceLabels: Record<FieldSource, string> = {
  profile: 'Iz profila korisnika',
  manual: 'Korisnik unosi',
  ignored: 'Ne traži se (služba, potpis)',
  auto: 'Današnji datum',
}

type MappingFieldRowProps = {
  field: MappingField
  catalog: Catalog
  errorReason: string | undefined
  /** The server's reason in words, when it sends one. */
  errorMessage?: string
  onChange: (field: MappingField) => void
}

export function MappingFieldRow({ field, catalog, errorReason, errorMessage, onChange }: MappingFieldRowProps) {
  const inputId = (part: string) => `field-${field.id}-${part}`
  const pdfFieldName = 'pdf_field_name' in field.placement
    ? `PDF polje: ${field.placement.pdf_field_name}`
    : `PDF stranica: ${field.placement.page + 1}`
  const fieldTypes = mvpFieldTypes(catalog)
  const hasOptions = field.source === 'manual' && fieldTypes.some((type) => type.type === field.type && type.has_options)

  function handleSourceChange(source: FieldSource) {
    if (source === 'auto') {
      if (field.type === 'date') {
        onChange({ ...field, source, auto_value: 'current_date', profile_key: null, field_slug: null, required: null, options: null })
      }
      return
    }
    const updated = { ...field, source, auto_value: null }
    if (source === 'profile') onChange({ ...updated, field_slug: null })
    if (source === 'manual') {
      onChange({ ...updated, profile_key: null, field_slug: field.field_slug || slugify(field.label) })
    }
    if (source === 'ignored') onChange({ ...updated, profile_key: null, field_slug: null, required: null })
  }

  function handleProfileKeyChange(key: string) {
    const profileKey = catalog.profile_keys.find((item) => item.key === key)
    // A profile field takes its type from the catalog (contracts/staff-api.md, PUT rules).
    onChange({ ...field, profile_key: profileKey ? profileKey.key : null, type: profileKey?.type ?? field.type, options: null })
  }

  return (
    <li
      id={mappingFieldElementId(field.id)}
      tabIndex={-1}
      aria-labelledby={inputId('label')}
      aria-invalid={errorReason ? true : undefined}
      className={`flex flex-col gap-3 rounded-lg border p-4 ${errorReason ? 'border-destructive bg-destructive/5' : 'border-border bg-card'}`}
    >
      <div className="flex flex-wrap items-center justify-between gap-2">
        <span id={inputId('label')} className="font-medium">{field.label}</span>
        <span className="min-w-0 wrap-break-word text-sm text-muted-foreground">{pdfFieldName}</span>
      </div>

      {errorReason && (
        <p role="alert" className="text-sm font-medium text-destructive">
          {errorMessage ? `Ovo polje nije ispravno: ${errorMessage}` : `Ovo polje nije ispravno (${errorReason}).`}
        </p>
      )}

      <div className="grid grid-cols-[repeat(auto-fit,minmax(min(100%,14rem),1fr))] gap-3">
        <label className="flex min-w-0 flex-col gap-1 text-sm">
          Oznaka
          <input
            value={field.label}
            onChange={(event) => onChange({ ...field, label: event.target.value })}
            className="rounded-md border border-border bg-background px-2 py-1.5"
          />
        </label>

        <label className="flex min-w-0 flex-col gap-1 text-sm">
          Izvor
          <select
            value={field.source}
            onChange={(event) => handleSourceChange(parseSource(event.target.value))}
            className="field-select"
          >
            {fieldSources.map((source) => (
              <option key={source} value={source} disabled={source === 'auto' && field.type !== 'date'}>
                {sourceLabels[source]}
              </option>
            ))}
          </select>
        </label>

        {field.source === 'profile' && (
          <label className="col-span-full flex min-w-0 flex-col gap-1 text-sm">
            Ključ iz kataloga
            <select
              value={field.profile_key ?? ''}
              onChange={(event) => handleProfileKeyChange(event.target.value)}
              className="field-select"
            >
              <option value="">– izaberi ključ –</option>
              {groupedProfileKeys(catalog).map(({ group, keys }) => (
                <optgroup key={group.id} label={group.labels.lat}>
                  {keys.map((profileKey) => (
                    <option key={profileKey.key} value={profileKey.key}>
                      {profileKey.labels.lat} ({profileKey.key})
                    </option>
                  ))}
                </optgroup>
              ))}
            </select>
          </label>
        )}

        {field.source === 'manual' && (
          <>
            <label className="flex min-w-0 flex-col gap-1 text-sm">
              Oznaka polja u profilu
              <input
                value={field.field_slug ?? ''}
                onChange={(event) => onChange({ ...field, field_slug: event.target.value })}
                className="rounded-md border border-border bg-background px-2 py-1.5 font-mono"
              />
            </label>
            <label className="flex min-w-0 flex-col gap-1 text-sm">
              Tip
              <select
                value={field.type}
                onChange={(event) => onChange({ ...field, type: event.target.value })}
                className="field-select"
              >
                {fieldTypes.map((fieldType) => (
                  <option key={fieldType.type} value={fieldType.type}>
                    {fieldType.labels.lat}
                  </option>
                ))}
              </select>
            </label>
          </>
        )}

        {field.source === 'profile' && (
          <p className="text-sm text-muted-foreground">Tip: {fieldTypeLabel(catalog, field.type)} (iz kataloga)</p>
        )}

        {field.source === 'auto' && (
          <p className="text-sm text-muted-foreground">Server upisuje datum izrade dokumenta.</p>
        )}

        {(field.source === 'profile' || field.source === 'manual') && (
          <label className="flex min-h-11 cursor-pointer items-center gap-2.5 self-end rounded-lg border border-border bg-background px-3 py-2 text-sm font-medium hover:border-primary">
            <input
              type="checkbox"
              checked={field.required === true}
              onChange={(event) => onChange({ ...field, required: event.target.checked })}
              className="size-4 shrink-0 accent-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
            />
            Obavezno polje
          </label>
        )}

        {hasOptions && (
          <OptionsEditor
            initialOptions={field.options ?? []}
            onChange={(options) => onChange({ ...field, options })}
          />
        )}
      </div>
    </li>
  )
}

function fieldTypeLabel(catalog: Catalog, type: string) {
  return catalog.field_types.find((fieldType) => fieldType.type === type)?.labels.lat ?? type
}

/** One option per line. The text is its own state, so blank lines can be typed before the next option. */
function OptionsEditor({ initialOptions, onChange }: { initialOptions: FieldOption[]; onChange: (options: FieldOption[]) => void }) {
  const [text, setText] = useState(() => initialOptions.map((option) => option.label).join('\n'))

  function handleChange(nextText: string) {
    setText(nextText)
    onChange(parseOptions(nextText, initialOptions))
  }

  return (
    <label className="col-span-full flex min-w-0 flex-col gap-1 text-sm">
      Opcije (jedna po redu)
      <textarea
        rows={3}
        value={text}
        onChange={(event) => handleChange(event.target.value)}
        className="rounded-md border border-border bg-background px-2 py-1.5"
      />
    </label>
  )
}

function parseOptions(text: string, existing: FieldOption[]): FieldOption[] {
  const labels = text.split('\n').map((line) => line.trim()).filter(Boolean)
  return labels.map((label) => existing.find((option) => option.label === label) ?? { value: slugify(label), label })
}

function parseSource(value: string): FieldSource {
  return value === 'manual' || value === 'ignored' || value === 'auto' ? value : 'profile'
}
