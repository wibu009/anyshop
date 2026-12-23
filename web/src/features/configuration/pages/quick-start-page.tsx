import type { Draft, Preset } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'

export function QuickStartPage() {
  const presets = useLoad<Preset[]>('/configuration/presets')
  const { busy, error, run } = useAction()
  return (
    <>
      <h1>Quick start</h1>
      <p className="muted">
        Choose the kind of shop that is closest to yours. You get its product types, settings, and a finished
        web shop as a draft, look at them, and publish. Everything can be changed later, and one shop can use several of them.
        Only want another look? <a href="#/design">Choose one of the ready looks</a>.
      </p>
      <ErrorBox error={presets.error ?? error} />
      {presets.data?.filter((p) => p.kind === 'Shop').map((preset) => (
        <section className="card" key={preset.key}>
          <h2>{preset.name}</h2>
          <p>{preset.description}</p>
          <button
            type="button"
            disabled={busy}
            onClick={() =>
              void run(async () => {
                const draft = await api.post<Draft>(`/configuration/presets/${preset.key}/draft`)
                window.location.hash = `#/configuration/drafts/${draft.id}`
              })
            }
          >
            Set up a {preset.name.toLowerCase()}
          </button>
        </section>
      ))}
    </>
  )
}
