// Shapes from contracts/staff-api.md ("Obrasci") and contracts/schemas/analysis-result.schema.json.

export type FieldSource = 'profile' | 'manual' | 'ignored' | 'auto'

export type PdfRect = [number, number, number, number]
export type PdfPagePlacement = { page: number; rect: PdfRect; segments?: PdfRect[] }
export type FieldOption = { value: string; label: string; rect?: PdfRect }

export type MappingField = {
  id: string
  label: string
  type: string
  source: FieldSource
  profile_key: string | null
  field_slug?: string | null
  required: boolean | null
  auto_value?: 'current_date' | null
  options?: FieldOption[] | null
  placement: { pdf_field_name: string } | PdfPagePlacement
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

/** One rejected field of a 422 invalid_mapping; `message` is the same reason in words for the clerk. */
export type MappingError = { field_id: string; reason: string; message?: string }
