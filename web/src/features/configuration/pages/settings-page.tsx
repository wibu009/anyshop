import { useState } from 'react'
import { createDraft } from '../create-draft'
import type { Setting } from '../types'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

type Value = Setting['value']

/** The input follows from the value, so a new setting on the server needs no change here. */
function SettingInput({ setting, value, onChange }: { setting: Setting; value: Value; onChange: (value: Value) => void }) {
  if (typeof setting.default === 'boolean') {
    return (
      <select value={String(value)} onChange={(e) => onChange(e.target.value === 'true')}>
        <option value="true">{t('Yes')}</option>
        <option value="false">{t('No')}</option>
      </select>
    )
  }
  if (setting.choices) {
    return (
      <select value={String(value)} onChange={(e) => onChange(e.target.value)}>
        {setting.choices.map((choice) => (
          <option key={choice} value={choice}>
            {say(choice)}
          </option>
        ))}
      </select>
    )
  }
  if (typeof setting.default === 'number') {
    return <input type="number" value={String(value)} onChange={(e) => onChange(e.target.value)} required />
  }
  return <textarea rows={2} value={String(value)} onChange={(e) => onChange(e.target.value)} />
}

export function SettingsPage() {
  const settings = useLoad<Setting[]>('/configuration/settings')
  const [entered, setEntered] = useState<Record<string, Value>>({})
  const { busy, error, run } = useAction()
  const groups = [...new Set(settings.data?.map((s) => s.group))]
  // A number field gives text while someone types.
  const read = (s: Setting) => {
    const value = entered[s.key] ?? s.value
    return typeof s.default === 'number' ? Number(value) : value
  }
  const changed = settings.data?.filter((s) => read(s) !== s.value) ?? []

  return (
    <>
      <h1>{t('Shop settings')}</h1>
      <p className="muted">{t('Changes are saved as a draft first. They count for new orders only, after you publish them.')}</p>
      <ErrorBox error={settings.error} />
      <form
        className="card wide"
        onSubmit={(e) => {
          e.preventDefault()
          void run(() =>
            createDraft(
              t('Change {changed}', { changed: changed.map((s) => say(s.name).toLowerCase()).join(', ') }).slice(0, 200),
              changed.map((s) => ({ section: 'settings', key: s.key, value: { value: read(s) } })),
            ),
          )
        }}
      >
        {groups.map((group) => (
          <section key={group}>
            <h2>{say(group)}</h2>
            {settings.data
              ?.filter((s) => s.group === group)
              .map((s) => (
                <Field key={s.key} label={say(s.name)}>
                  <SettingInput
                    setting={s}
                    value={entered[s.key] ?? s.value}
                    onChange={(value) => setEntered((all) => ({ ...all, [s.key]: value }))}
                  />
                  <small className="muted">{say(s.description)}</small>
                </Field>
              ))}
          </section>
        ))}
        <button disabled={busy || changed.length === 0}>{t('Save as draft')}</button>
        <ErrorBox error={error} />
      </form>
    </>
  )
}
