// Shapes from contracts/staff-api.md ("Procesi") and contracts/schemas/field-descriptor.schema.json.

export type ProcessSummary = {
  id: string
  name: string
  templates: { id: string; name: string }[]
  field_count: number
  qr_text: string
  created_at: string
  updated_at: string
}

export type FieldDescriptor = {
  key: string
  type: string
  label: string
  required: boolean
  options?: { value: string; label: string }[]
}

export type ProcessDetail = ProcessSummary & { fields: FieldDescriptor[] }

export type ProcessInput = { name: string; template_ids: string[] }
