import { formatSubmissionValue } from './submission-messages'
import type { SubmissionValue } from './submission-types'

export function SubmissionValues({ values }: { values: SubmissionValue[] }) {
  if (values.length === 0) return <p className="text-sm text-muted-foreground">Podnesak nema popunjenih polja.</p>

  return (
    <dl className="grid grid-cols-1 gap-x-6 gap-y-3 sm:grid-cols-[minmax(10rem,auto)_1fr]">
      {values.map((field) => (
        <div key={field.key} className="contents">
          <dt className="text-sm text-muted-foreground">{field.label}</dt>
          <dd className="font-medium break-words">{formatSubmissionValue(field)}</dd>
        </div>
      ))}
    </dl>
  )
}
