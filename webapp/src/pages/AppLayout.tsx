import { Outlet } from 'react-router'
import { useAuth } from '@/auth'
import { ConnectionStatusBadge, useConnectionStatus } from '@/realtime'

/** Shell for every signed-in page: who is at the desk, and sign-out. Navigation arrives in task 7.4. */
export function AppLayout() {
  const { session, logout } = useAuth()
  const connectionStatus = useConnectionStatus()

  return (
    <div className="flex min-h-screen flex-col">
      <header className="flex items-center justify-between gap-4 border-b border-border bg-card px-6 py-3">
        <div className="flex items-center gap-4">
          <span className="text-lg font-semibold text-primary">TapNi</span>
          <ConnectionStatusBadge status={connectionStatus} />
        </div>
        <div className="flex items-center gap-4 text-sm">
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
      <div className="flex-1 p-6">
        <Outlet />
      </div>
    </div>
  )
}
