import { TestSignalPanel, useTestSignal } from '@/desk'
import { useConnectionStatus } from '@/realtime'
import { PlaceholderPanel } from './PlaceholderPanel'

export function DeskPage() {
  const testSignal = useTestSignal()
  const isLive = useConnectionStatus() === 'connected'

  return (
    <main className="flex flex-col gap-6">
      <h1 className="text-2xl font-semibold">Šalter</h1>
      <PlaceholderPanel title="Podnesci na čekanju">
        Ovde se pojavljuju podnesci čim ih terminal šaltera preda. Lista stiže u sledećoj fazi (tok A).
      </PlaceholderPanel>
      <TestSignalPanel
        onSend={testSignal.send}
        isSending={testSignal.isSending}
        isLive={isLive}
        sendError={testSignal.sendError}
        lastReceived={testSignal.lastReceived}
      />
    </main>
  )
}
