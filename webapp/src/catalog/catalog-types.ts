// GET /api/catalog: {version, field_types, groups, profile_keys} — the only source of profile keys and types.

type Labels = { lat: string; cyr: string; en: string }

export type FieldTypeInfo = {
  type: string
  status: 'mvp' | 'later'
  labels: Labels
  has_options: boolean
  description?: string
}

export type CatalogGroup = { id: string; labels: Labels }

export type ProfileKeyInfo = { key: string; type: string; labels: Labels }

export type Catalog = {
  version: number
  field_types: FieldTypeInfo[]
  groups: CatalogGroup[]
  profile_keys: ProfileKeyInfo[]
}
