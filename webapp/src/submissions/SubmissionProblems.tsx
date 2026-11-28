import { problemReasonMessages } from './submission-messages'
import type { SubmissionProblem } from './submission-types'

/** Disputed fields of a rejected submission. The server sends no values here, and none are shown. */
export function SubmissionProblems({ problems }: { problems: SubmissionProblem[] }) {
  return (
    <section aria-labelledby="problems-title" className="flex flex-col gap-3 rounded-xl border border-destructive/40 bg-destructive/5 p-5">
      <header className="flex flex-col gap-1">
        <h2 id="problems-title" className="text-lg font-semibold text-destructive">Podnesak je odbijen</h2>
        <p className="text-sm">
          Reci stranci da u aplikaciji ispravi navedena polja i ponovo prisloni telefon. Dokumenti nisu napravljeni.
        </p>
      </header>
      <ul className="flex flex-col gap-1">
        {problems.map((problem) => (
          <li key={`${problem.key}-${problem.reason}`}>
            <span className="font-medium">{problem.label}</span>: {problemReasonMessages[problem.reason]}
          </li>
        ))}
      </ul>
    </section>
  )
}
