import { PlaceholderPanel } from './PlaceholderPanel'

export function ProcessesPage() {
  return (
    <main className="flex flex-col gap-6">
      <h1 className="text-2xl font-semibold">Procesi</h1>
      <PlaceholderPanel title="Procesi ustanove">
        Pravljenje procesa od potvrđenih obrazaca i štampa QR koda procesa stižu u sledećoj fazi (tok C).
      </PlaceholderPanel>
    </main>
  )
}
