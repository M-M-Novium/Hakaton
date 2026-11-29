import { Outlet, useLocation } from 'react-router'
import { describeError } from '@/api/describe-error'
import { TestSignalPanel, useTestSignal } from '@/desk'
import { useConnectionStatus } from '@/realtime'
import { SubmissionList, useSubmissionList } from '@/submissions'
import { useAuth } from '@/auth'
import './DeskPage.css'

/** The desk workspace: waiting submissions on the left, the opened one on the right. */
export function DeskPage() {
  const { session } = useAuth()
  const { query, newIds, markSeen, announcement } = useSubmissionList()
  const testSignal = useTestSignal()
  const isLive = useConnectionStatus() === 'connected'
  const submissions = query.data?.submissions
  const unseenCount = submissions?.filter((item) => newIds.has(item.submission_id)).length
  const attentionCount = submissions?.filter(
    (item) => item.status === 'rejected' || item.failed_document_count > 0,
  ).length

  return (
    <main className="desk-workspace">
      <header className="workspace-banner">
        <h1>Šalter</h1>
        {session?.user.desk && <p className="desk-station">{session.user.desk.name}</p>}
      </header>
      <dl className="desk-overview" aria-label="Pregled reda na šalteru">
        <div>
          <dt>Na čekanju</dt>
          <dd>{submissions?.length ?? '—'}</dd>
        </div>
        <div>
          <dt>Novi podnesci</dt>
          <dd>{unseenCount ?? '—'}</dd>
        </div>
        <div>
          <dt>Sa nepravilnostima</dt>
          <dd>{attentionCount ?? '—'}</dd>
        </div>
      </dl>
      <div className="desk-columns">
        <div className="flex min-w-0 flex-col gap-3">
          <section aria-labelledby="queue-title" className="desk-queue">
            <h2 id="queue-title">Podnesci na čekanju</h2>
            <p aria-live="polite" className="sr-only">{announcement}</p>
            {query.isPending && <p className="text-sm text-muted-foreground">Učitavanje podnesaka…</p>}
            {query.isError && (
              <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
                {describeError(query.error)}
              </p>
            )}
            {submissions && <SubmissionList submissions={submissions} newIds={newIds} onOpen={markSeen} />}
          </section>
          <TestSignalPanel
            onSend={testSignal.send}
            isSending={testSignal.isSending}
            isLive={isLive}
            sendError={testSignal.sendError}
            lastReceived={testSignal.lastReceived}
          />
        </div>
        <div className="min-w-0"><Outlet /></div>
      </div>
    </main>
  )
}

/** Right-hand side before a submission is opened; also shows why the clerk was sent back here. */
export function DeskIdlePanel() {
  const notice = readNotice(useLocation().state)

  return (
    <section className="desk-idle">
      {notice && (
        <p role="status" className="rounded-md bg-warning/15 px-3 py-2 text-sm font-medium">
          {notice}
        </p>
      )}
      <div className="desk-idle-content">
        <span className="desk-document-icon" aria-hidden="true" />
        <h2>Pregled podneska</h2>
        <p>Izaberi podnesak sa liste da vidiš podatke i dokumente.</p>
      </div>
      <div className="desk-workflow">
        <h3>Tok obrade</h3>
        <ol>
          <li>
            <strong>Prijem</strong>
            <span>Stranka prislanja telefon na terminal.</span>
          </li>
          <li>
            <strong>Provera</strong>
            <span>Otvori podnesak i proveri podatke i dokumente.</span>
          </li>
          <li>
            <strong>Štampa</strong>
            <span>Odštampaj dokumente i označi podnesak kao odštampan.</span>
          </li>
        </ol>
      </div>
    </section>
  )
}

function readNotice(state: unknown) {
  if (typeof state !== 'object' || state === null || !('notice' in state)) return undefined
  return typeof state.notice === 'string' ? state.notice : undefined
}
