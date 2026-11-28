import { PlaceholderPanel } from './PlaceholderPanel'

export function TemplatesPage() {
  return (
    <main className="flex flex-col gap-6">
      <h1 className="text-2xl font-semibold">Obrasci</h1>
      <PlaceholderPanel title="Obrasci ustanove">
        Otpremanje PDF obrazaca, pregled predloga mapiranja i potvrda stižu u sledećoj fazi (tok C).
      </PlaceholderPanel>
    </main>
  )
}
