import { Outlet, useLocation } from 'react-router'
import { describeError } from '@/api/describe-error'
import { TestSignalPanel, useTestSignal } from '@/desk'
import { useConnectionStatus } from '@/realtime'
import { SubmissionList, useSubmissionList } from '@/submissions'

/** The desk workspace: waiting submissions on the left, the opened one on the right. */
export function DeskPage() {
  const { query, newIds, markSeen, announcement } = useSubmissionList()
  const testSignal = useTestSignal()
  const isLive = useConnectionStatus() === 'connected'

  return (
    <main className="grid grid-cols-1 gap-6 lg:grid-cols-[22rem_1fr]">
      <h1 className="sr-only">Šalter</h1>
      <div className="flex flex-col gap-6">
        <section aria-labelledby="queue-title" className="flex flex-col gap-3">
          <h2 id="queue-title" className="text-lg font-semibold">Podnesci na čekanju</h2>
          <p aria-live="polite" className="sr-only">{announcement}</p>
          {query.isPending && <p className="text-sm text-muted-foreground">Učitavanje podnesaka…</p>}
          {query.isError && (
            <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
              {describeError(query.error)}
            </p>
          )}
          {query.data && <SubmissionList submissions={query.data.submissions} newIds={newIds} onOpen={markSeen} />}
        </section>
        <TestSignalPanel
          onSend={testSignal.send}
          isSending={testSignal.isSending}
          isLive={isLive}
          sendError={testSignal.sendError}
          lastReceived={testSignal.lastReceived}
        />
      </div>
      <Outlet />
    </main>
  )
}

/** Right-hand side before a submission is opened; also shows why the clerk was sent back here. */
export function DeskIdlePanel() {
  const notice = readNotice(useLocation().state)

  return (
    <section className="flex flex-col gap-3 rounded-xl border border-dashed border-border bg-card p-6">
      {notice && (
        <p role="status" className="rounded-md bg-warning/15 px-3 py-2 text-sm font-medium">
          {notice}
        </p>
      )}
      <p className="text-muted-foreground">Izaberi podnesak sa liste da vidiš podatke i dokumente.</p>
    </section>
  )
}

function readNotice(state: unknown) {
  if (typeof state !== 'object' || state === null || !('notice' in state)) return undefined
  return typeof state.notice === 'string' ? state.notice : undefined
}
