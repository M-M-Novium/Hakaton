import { Link } from 'react-router'
import type { TemplateSummary } from './template-types'

type TemplateListProps = {
  templates: TemplateSummary[]
  onDelete: (template: TemplateSummary) => void
  deletingId: string | undefined
}

export function TemplateList({ templates, onDelete, deletingId }: TemplateListProps) {
  if (templates.length === 0) {
    return <p className="rounded-xl bg-accent-surface px-4 py-6 text-muted-foreground">Ustanova još nema obrazaca. Otpremi prvi PDF obrazac.</p>
  }

  return (
    <ul aria-label="Obrasci ustanove" className="grid gap-3">
      {templates.map((template) => (
        <li key={template.id} className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-border bg-background px-4 py-3">
          <span className="flex min-w-0 flex-col gap-1">
            <Link to={`/obrasci/${template.id}`} className="break-words text-lg font-semibold text-primary hover:underline">
              {template.name}
            </Link>
            <span className="flex flex-wrap gap-3 text-sm text-muted-foreground">
              <TemplateStatus status={template.status} />
              <span>{formatProcessCount(template.process_count)}</span>
            </span>
          </span>
          <button
            type="button"
            onClick={() => onDelete(template)}
            disabled={deletingId === template.id}
            aria-label={`Obriši obrazac ${template.name}`}
            className="min-h-10 rounded-lg border border-border bg-card px-3 text-sm font-medium hover:bg-muted disabled:opacity-60"
          >
            {deletingId === template.id ? 'Brisanje…' : 'Obriši'}
          </button>
        </li>
      ))}
    </ul>
  )
}

export function TemplateStatus({ status }: { status: TemplateSummary['status'] }) {
  return status === 'confirmed' ? (
    <span className="font-medium text-success">Potvrđen</span>
  ) : (
    <span className="font-medium text-warning">Nacrt – mapiranje nije potvrđeno</span>
  )
}

function formatProcessCount(count: number) {
  if (count === 0) return 'nije ni u jednom procesu'
  if (count === 1) return 'u 1 procesu'
  return `u ${count} procesa`
}
