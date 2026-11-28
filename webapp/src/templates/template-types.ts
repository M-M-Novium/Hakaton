// Shapes from contracts/staff-api.md ("Obrasci") and contracts/schemas/analysis-result.schema.json.

export type FieldSource = 'profile' | 'manual' | 'ignored'

export type FieldOption = { value: string; label: string }

export type MappingField = {
  id: string
  label: string
  type: string
  source: FieldSource
  profile_key: string | null
  field_slug?: string | null
  required: boolean | null
  options?: FieldOption[] | null
  placement: { pdf_field_name: string } | Record<string, unknown>
}

export type Mapping = {
  document_type: string
  document_name: string
  analyzer_version: string
  fields: MappingField[]
}

export type TemplateSummary = {
  id: string
  name: string
  status: 'draft' | 'confirmed'
  analyzer_version: string
  created_at: string
  updated_at: string
  process_count: number
}

export type Template = TemplateSummary & { mapping: Mapping }

export type MappingError = { field_id: string; reason: string }
