import { Link } from 'react-router'

/** Shown instead of a page that crashed, so one failure never leaves the clerk with a blank screen. */
export function RouteErrorPage() {
  return (
    <main role="alert" className="mx-auto flex max-w-xl flex-col gap-3 p-6">
      <h1 className="text-2xl font-semibold">Nešto nije u redu sa ovom stranicom</h1>
      <p className="text-muted-foreground">
        Došlo je do neočekivane greške. Vrati se na šalter; ako se ponovi, osveži stranicu.
      </p>
      <div>
        <Link to="/" className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:bg-primary/90">
          Nazad na šalter
        </Link>
      </div>
    </main>
  )
}
