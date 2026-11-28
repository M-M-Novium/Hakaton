import { useState } from 'react'
import { groupedProfileKeys, mvpFieldTypes, type Catalog } from '@/catalog'
import { slugify } from './template-problems'
import type { FieldOption, FieldSource, MappingField } from './template-types'

const fieldSources = ['profile', 'manual', 'ignored'] as const satisfies readonly FieldSource[]

const sourceLabels: Record<FieldSource, string> = {
  profile: 'Iz profila korisnika',
  manual: 'Korisnik unosi',
  ignored: 'Ne traži se (služba, potpis)',
}

type MappingFieldRowProps = {
  field: MappingField
  catalog: Catalog
  errorReason: string | undefined
  onChange: (field: MappingField) => void
}

export function MappingFieldRow({ field, catalog, errorReason, onChange }: MappingFieldRowProps) {
  const inputId = (part: string) => `field-${field.id}-${part}`
  const pdfFieldName = 'pdf_field_name' in field.placement ? String(field.placement.pdf_field_name) : '–'
  const fieldTypes = mvpFieldTypes(catalog)
  const hasOptions = field.source === 'manual' && fieldTypes.some((type) => type.type === field.type && type.has_options)

  function handleSourceChange(source: FieldSource) {
    if (source === 'profile') onChange({ ...field, source, field_slug: null })
    if (source === 'manual') {
      onChange({ ...field, source, profile_key: null, field_slug: field.field_slug || slugify(field.label) })
    }
    if (source === 'ignored') onChange({ ...field, source, profile_key: null, field_slug: null, required: null })
  }

  function handleProfileKeyChange(key: string) {
    const profileKey = catalog.profile_keys.find((item) => item.key === key)
    // A profile field takes its type from the catalog (contracts/staff-api.md, PUT rules).
    onChange({ ...field, profile_key: profileKey ? profileKey.key : null, type: profileKey?.type ?? field.type, options: null })
  }

  return (
    <li
      aria-labelledby={inputId('label')}
      aria-invalid={errorReason ? true : undefined}
      className={`flex flex-col gap-3 rounded-lg border p-4 ${errorReason ? 'border-destructive bg-destructive/5' : 'border-border bg-card'}`}
    >
      <div className="flex flex-wrap items-center justify-between gap-2">
        <span id={inputId('label')} className="font-medium">{field.label}</span>
        <span className="text-xs text-muted-foreground">PDF polje: {pdfFieldName}</span>
      </div>

      {errorReason && (
        <p role="alert" className="text-sm font-medium text-destructive">
          Ovo polje nije ispravno ({errorReason}).
        </p>
      )}

      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <label className="flex flex-col gap-1 text-sm">
          Oznaka
          <input
            value={field.label}
            onChange={(event) => onChange({ ...field, label: event.target.value })}
            className="rounded-md border border-border bg-background px-2 py-1.5"
          />
        </label>

        <label className="flex flex-col gap-1 text-sm">
          Izvor
          <select
            value={field.source}
            onChange={(event) => handleSourceChange(parseSource(event.target.value))}
            className="rounded-md border border-border bg-background px-2 py-1.5"
          >
            {fieldSources.map((source) => (
              <option key={source} value={source}>
                {sourceLabels[source]}
              </option>
            ))}
          </select>
        </label>

        {field.source === 'profile' && (
          <label className="flex flex-col gap-1 text-sm sm:col-span-2">
            Ključ iz kataloga
            <select
              value={field.profile_key ?? ''}
              onChange={(event) => handleProfileKeyChange(event.target.value)}
              className="rounded-md border border-border bg-background px-2 py-1.5"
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
            <label className="flex flex-col gap-1 text-sm">
              Oznaka polja u profilu
              <input
                value={field.field_slug ?? ''}
                onChange={(event) => onChange({ ...field, field_slug: event.target.value })}
                className="rounded-md border border-border bg-background px-2 py-1.5 font-mono"
              />
            </label>
            <label className="flex flex-col gap-1 text-sm">
              Tip
              <select
                value={field.type}
                onChange={(event) => onChange({ ...field, type: event.target.value })}
                className="rounded-md border border-border bg-background px-2 py-1.5"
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

        {field.source !== 'ignored' && (
          <label className="flex flex-col gap-1 text-sm">
            Obaveznost
            <select
              value={field.required === null ? '' : String(field.required)}
              onChange={(event) => onChange({ ...field, required: parseRequired(event.target.value) })}
              className="rounded-md border border-border bg-background px-2 py-1.5"
            >
              <option value="">– odredi –</option>
              <option value="true">Obavezno</option>
              <option value="false">Nije obavezno</option>
            </select>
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

function parseRequired(value: string) {
  if (value === 'true') return true
  if (value === 'false') return false
  return null
}

/** One option per line. The text is its own state, so blank lines can be typed before the next option. */
function OptionsEditor({ initialOptions, onChange }: { initialOptions: FieldOption[]; onChange: (options: FieldOption[]) => void }) {
  const [text, setText] = useState(() => initialOptions.map((option) => option.label).join('\n'))

  function handleChange(nextText: string) {
    setText(nextText)
    onChange(parseOptions(nextText))
  }

  return (
    <label className="flex flex-col gap-1 text-sm sm:col-span-2">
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

function parseOptions(text: string): FieldOption[] {
  const labels = text.split('\n').map((line) => line.trim()).filter(Boolean)
  return labels.map((label) => ({ value: slugify(label), label }))
}

function parseSource(value: string): FieldSource {
  return value === 'manual' || value === 'ignored' ? value : 'profile'
}
