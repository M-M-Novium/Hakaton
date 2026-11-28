import { NavLink, Outlet, useLocation } from 'react-router'
import { useAuth } from '@/auth'
import { ConnectionStatusBadge, useConnectionStatus } from '@/realtime'

const navigation = [
  { to: '/', label: 'Šalter' },
  { to: '/obrasci', label: 'Obrasci' },
  { to: '/procesi', label: 'Procesi' },
  { to: '/stanje', label: 'Stanje sistema' },
]

/** Shell for every signed-in page: navigation, who is at the desk, live status and sign-out. */
export function AppLayout() {
  const { session, logout } = useAuth()
  const connectionStatus = useConnectionStatus()
  const location = useLocation()

  return (
    <div className="flex min-h-screen flex-col">
      <header className="flex flex-wrap items-center justify-between gap-4 border-b border-border bg-card px-6 py-3">
        <div className="flex flex-wrap items-center gap-6">
          <span className="text-lg font-semibold text-primary">TapNi</span>
          <nav aria-label="Glavna navigacija">
            <ul className="flex flex-wrap gap-1">
              {navigation.map((item) => (
                <li key={item.to}>
                  <NavLink
                    to={item.to}
                    end={item.to === '/'}
                    className={({ isActive }) => {
                      const isCurrent = isActive || (item.to === '/' && location.pathname.startsWith('/podnesci/'))
                      return `rounded-md px-3 py-1.5 text-sm font-medium ${isCurrent ? 'bg-primary/10 text-primary' : 'hover:bg-muted'}`
                    }}
                  >
                    {item.label}
                  </NavLink>
                </li>
              ))}
            </ul>
          </nav>
        </div>
        <div className="flex flex-wrap items-center gap-4 text-sm">
          <ConnectionStatusBadge status={connectionStatus} />
          {session && (
            <span className="text-muted-foreground">
              {session.user.display_name}
              {session.user.desk && ` · ${session.user.desk.name}`}
            </span>
          )}
          <button
            type="button"
            onClick={logout}
            className="rounded-md border border-border px-3 py-1.5 font-medium hover:bg-muted"
          >
            Odjavi se
          </button>
        </div>
      </header>
      <div className="mx-auto w-full max-w-5xl flex-1 p-6">
        <Outlet />
      </div>
    </div>
  )
}
