import { starterChanges } from '../starter'
import type { Configuration, Draft, Preset } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

export function QuickStartPage() {
  const presets = useLoad<Preset[]>('/configuration/presets')
  const { busy, error, run } = useAction()
  return (
    <>
      <h1>{t('Quick start')}</h1>
      <p className="muted">
        {t('Choose the kind of shop that is closest to yours. You get its product types, settings, and a finished web shop as a draft, look at them, and publish. Everything can be changed later, and one shop can use several of them. Only want another look? {link}.', { link: <a href="#/design">{t('Choose one of the ready looks')}</a> })}
      </p>
      <ErrorBox error={presets.error ?? error} />
      {presets.data?.filter((p) => p.kind === 'Shop').map((preset) => (
        <section className="card" key={preset.key}>
          <h2>{say(preset.name)}</h2>
          <p>{say(preset.description)}</p>
          <button
            type="button"
            disabled={busy}
            onClick={() =>
              void run(async () => {
                const { sections } = await api.get<Configuration>('/configuration')
                const draft = await api.post<Draft>(`/configuration/presets/${preset.key}/draft`)
                const changes = await starterChanges(draft.changes, sections.productTypes)
                // Even if this does not work, the draft is there, in English. A second try would make another one.
                if (JSON.stringify(changes) !== JSON.stringify(draft.changes)) await api.put(`/configuration/drafts/${draft.id}`, { title: draft.title, revision: draft.revision, changes }).catch(() => undefined)
                window.location.hash = `#/configuration/drafts/${draft.id}`
              })
            }
          >
            {t('Set up a {name}', { name: say(preset.name).toLowerCase() })}
          </button>
        </section>
      ))}
    </>
  )
}
