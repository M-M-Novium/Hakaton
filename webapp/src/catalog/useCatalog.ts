import { useQuery } from '@tanstack/react-query'
import { useAuth } from '@/auth'
import type { Catalog } from './catalog-types'

export function useCatalog() {
  const { api } = useAuth()

  return useQuery({
    queryKey: ['catalog'],
    queryFn: () => api.request<Catalog>('/api/catalog'),
    // The catalog only changes with a deploy.
    staleTime: Infinity,
  })
}

export function mvpFieldTypes(catalog: Catalog) {
  return catalog.field_types.filter((fieldType) => fieldType.status === 'mvp')
}

/** Profile keys grouped by catalog group, in catalog order, for a grouped <select>. */
export function groupedProfileKeys(catalog: Catalog) {
  return catalog.groups
    .map((group) => ({
      group,
      keys: catalog.profile_keys.filter((profileKey) => profileKey.key.startsWith(`${group.id}.`)),
    }))
    .filter(({ keys }) => keys.length > 0)
}
