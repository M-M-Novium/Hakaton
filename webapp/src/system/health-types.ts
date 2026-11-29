// GET /health (backend Features/Health): API, database and analyzer report separately.

export type ComponentState = 'up' | 'down'

export type HealthReport = {
  status: 'healthy' | 'degraded' | 'unhealthy'
  checked_at: string
  components: {
    api: { status: ComponentState; version: string; catalog_keys: number }
    database: { status: ComponentState }
    analyzer: { status: ComponentState; version: string | null; catalog_keys: number | null }
  }
}
