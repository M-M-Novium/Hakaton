import { Link, NavLink, Outlet, useLocation } from 'react-router'
import { useAuth } from '@/auth'
import { ThemeToggle } from '@/app/ThemeToggle'
import { clearToasts, Toaster } from '@/toast'

import './Workspace.css'

const navigation = [
  { to: '/', label: 'Šalter' },
  { to: '/obrasci', label: 'Obrasci' },
  { to: '/procesi', label: 'Procesi' },
  { to: '/stanje', label: 'Stanje sistema' },
]

/** Navigation and sign-out for signed-in pages. */
export function AppLayout() {
  const { logout } = useAuth()
  const location = useLocation()
  const isDesk = location.pathname === '/' || location.pathname.startsWith('/podnesci/')

  return (
    <div className="flex min-h-screen flex-col">
      <header className="flex flex-wrap items-center justify-between gap-4 border-b border-border bg-card px-6 py-4">
        <div className="flex flex-wrap items-center gap-6">
          <Link to="/" className="-mx-2 rounded-md px-2 py-1 text-xl font-bold tracking-tight text-primary hover:bg-primary/10 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary motion-safe:transition-colors">
            TapNi
          </Link>
          <nav aria-label="Glavna navigacija">
            <ul className="flex flex-wrap gap-1">
              {navigation.map((item) => (
                <li key={item.to}>
                  <NavLink
                    to={item.to}
                    end={item.to === '/'}
                    className={({ isActive }) => {
                      const isCurrent = isActive || (item.to === '/' && isDesk)
                      return `block rounded-md px-3 py-1.5 text-sm font-medium ${isCurrent ? 'bg-accent-surface text-primary' : 'hover:bg-muted'}`
                    }}
                  >
                    {item.label}
                  </NavLink>
                </li>
              ))}
            </ul>
          </nav>
        </div>
        <div className="ml-auto flex flex-wrap items-center gap-2">
          <ThemeToggle />
          <button
            type="button"
            onClick={() => {
              clearToasts()
              logout()
            }}
            className="rounded-md border border-border px-3 py-1.5 text-sm font-medium hover:border-primary hover:bg-primary hover:text-primary-foreground focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary motion-safe:transition-colors"
          >
            Odjavi se
          </button>
        </div>
      </header>
      <div className="mx-auto w-full max-w-[90rem] flex-1 p-4 sm:p-6">
        <Outlet />
      </div>
      <Toaster />
    </div>
  )
}
