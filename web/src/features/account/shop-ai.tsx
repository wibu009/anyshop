import { useState } from 'react'
import type { AiWork } from './ai-work'
import { useSensitiveAction } from './use-sensitive-action'
import { api } from '../../shared/api/client'
import { formatTime } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'
import { say } from '../../shared/i18n/say'

interface Provider {
  key: string
  name: string
  /** Null if the owner enters it. */
  address: string | null
  keysPage: string | null
  /** A local AI has no key. */
  needsKey: boolean
  models: { id: string; name: string; fits: string }[]
}

interface Employee {
  id: string
  name: string
  style: string
  provider: string
  address: string | null
  model: string
  mostPerDay: number
  doneToday: number
  isPaused: boolean
  /** Why it does not work. */
  problem: string | null
  createdAt: string
}

export interface Team {
  canKeepSecrets: boolean
  providers: Provider[]
  designers: Employee[]
}

const otherModel = 'other'
const styles = [t('Calm and tidy. Few words, much space.'), t('Loves bright colors and short jokes. Good for events.'), t('Careful with texts: simple words, no exaggeration.')]

/** An AI that works in this shop with the key of its provider. */
export function EmployeeForm({ team, employee, onSaved, onCancel }: { team: Team; employee?: Employee; onSaved: (team: Team) => void; onCancel: () => void }) {
  // Made once, so sending again after a lost answer does not employ two.
  const [id] = useState(() => employee?.id ?? crypto.randomUUID())
  const [name, setName] = useState(employee?.name ?? '')
  const [style, setStyle] = useState(employee?.style ?? '')
  const [provider, setProvider] = useState(team.providers.find((p) => p.key === employee?.provider) ?? team.providers[0]!)
  const [address, setAddress] = useState(employee?.address ?? '')
  const [model, setModel] = useState(employee?.model ?? provider.models[0]?.id ?? '')
  const [key, setKey] = useState('')
  const [mostPerDay, setMostPerDay] = useState(String(employee?.mostPerDay ?? 30))
  const [loaded, setLoaded] = useState<string[]>()
  const [isTyping, setIsTyping] = useState(provider.models.length === 0 || !provider.models.some((m) => m.id === model))
  const { busy, error, run, dialog } = useSensitiveAction()
  const isTyped = provider.address === null
  const keepsKey = employee !== undefined && employee.provider === provider.key && (!isTyped || employee.address === address)
  const access = { provider: provider.key, address: isTyped ? address.trim() : null, key: key || null }
  const choose = (next: Provider) => {
    setProvider(next)
    // It belongs to the other provider.
    setKey('')
    setLoaded(undefined)
    setModel(next.models[0]?.id ?? '')
    setIsTyping(next.models.length === 0)
  }
  const hasLocal = team.providers.some((p) => !p.needsKey)
  return (
    <>
      <form
        className="card narrow"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => onSaved(await api.put<Team>(`/ai-employees/${id}`, { ...access, name, style, model, mostPerDay: Number(mostPerDay) })))
        }}
      >
        <h2>{employee ? t('Change {name}', { name: employee.name }) : t('An AI in this shop')}</h2>
        <Field label={t('Name')} error={fieldError(error, 'name')}>
          <input value={name} onChange={(e) => setName(e.target.value)} maxLength={60} placeholder={t('Mai')} required />
        </Field>
        <Field label={t('Provider')} error={fieldError(error, 'provider')}>
          <select value={provider.key} onChange={(e) => choose(team.providers.find((p) => p.key === e.target.value)!)}>
            {team.providers.map((p) => (
              <option key={p.key} value={p.key}>
                {p.name}
              </option>
            ))}
          </select>
        </Field>
        {isTyped && (
          <Field label={t('Address')} error={fieldError(error, 'address')}>
            <input value={address} onChange={(e) => setAddress(e.target.value)} placeholder="https://openrouter.ai/api/v1" required />
          </Field>
        )}
        {!hasLocal && (
          <p className="muted">{t('An AI on a computer of yours, such as Ollama or LM Studio, works too. Whoever runs the server sets its address as Ai:LocalAddress, and then it is in this list.')}</p>
        )}
        {!provider.needsKey && <p className="muted">{t('It needs no key and costs nothing, but it is slower. Take a model that can use tools, and give it a context of 32,000 tokens or more.')}</p>}
        {provider.needsKey && (
          <Field label={t('Key')} error={fieldError(error, 'key')}>
            <input type="password" autoComplete="off" value={key} onChange={(e) => setKey(e.target.value)} placeholder={keepsKey ? t('Saved. Leave it empty to keep it.') : ''} required={!keepsKey} />
          </Field>
        )}
        {provider.keysPage && (
          <p className="muted">
            {t('You make one at {link}. Set a monthly limit there, too.', { link: <a href={provider.keysPage} target="_blank" rel="noopener noreferrer">
              {new URL(provider.keysPage).host}
            </a> })}
          </p>
        )}
        <Field label={t('Model')} error={fieldError(error, 'model')}>
          <select
            value={isTyping ? otherModel : model}
            onChange={(e) => {
              setIsTyping(e.target.value === otherModel)
              setModel(e.target.value === otherModel ? '' : e.target.value)
            }}
          >
            {provider.models.length > 0 && (
              <optgroup label={t('Well known')}>
                {provider.models.map((m) => (
                  <option key={m.id} value={m.id}>
                    {m.name}: {say(m.fits).toLowerCase()}
                  </option>
                ))}
              </optgroup>
            )}
            {loaded && (
              <optgroup label={t('All of your key')}>
                {loaded
                  .filter((m) => !provider.models.some((known) => known.id === m))
                  .map((m) => (
                    <option key={m}>{m}</option>
                  ))}
              </optgroup>
            )}
            <option value={otherModel}>{t('Type another one…')}</option>
          </select>
        </Field>
        {isTyping && (
          <Field label={t('Name of the model')}>
            <input value={model} onChange={(e) => setModel(e.target.value)} maxLength={100} required />
          </Field>
        )}
        <p>
          <button type="button" className="secondary" disabled={busy || (provider.needsKey && !key && !keepsKey)} onClick={() => void run(async () => setLoaded(await api.post<string[]>('/ai-employees/models', { ...access, id })))}>
            {loaded ? t('{loaded} models loaded', { loaded: loaded.length }) : t('Load all models of this key')}
          </button>
        </p>
        <Field label={t('How it works (optional)')} error={fieldError(error, 'style')}>
          <textarea rows={3} maxLength={500} value={style} onChange={(e) => setStyle(e.target.value)} placeholder={styles[team.designers.length % styles.length]} />
        </Field>
        <Field label={t('Wishes in a day, at most')} error={fieldError(error, 'mostPerDay')}>
          <input type="number" min={1} max={200} value={mostPerDay} onChange={(e) => setMostPerDay(e.target.value)} required />
        </Field>
        <div className="tools">
          <button disabled={busy}>{busy ? t('Trying it…') : t('Try it and save')}</button>
          <button type="button" className="secondary" onClick={onCancel}>
            {t('Back')}
          </button>
        </div>
        <ErrorBox error={error} />
      </form>
      {/* It has a form of its own. */}
      {dialog}
    </>
  )
}

export function EmployeeCard({ employee, team, now, onEdit, onChanged }: { employee: Employee; team: Team; now?: AiWork; onEdit: () => void; onChanged: (team: Team) => void }) {
  const { busy, error, run, dialog } = useSensitiveAction()
  const provider = team.providers.find((p) => p.key === employee.provider)
  const model = provider?.models.find((m) => m.id === employee.model)?.name ?? employee.model
  const isDone = employee.doneToday >= employee.mostPerDay
  const [state, tone] = employee.problem ? [t('Cannot work'), 'bad'] : employee.isPaused ? [t('On a break'), undefined] : now ? [t('Works'), 'wait'] : isDone ? [t('Done for today'), 'wait'] : [t('Ready'), 'good']
  return (
    <section className="card" aria-label={employee.name}>
      <h3>{employee.name}</h3>
      <p>
        <span className="state" data-tone={tone}>
          {state}
        </span>
      </p>
      {now && (
        <p>
          “{now.text}” <span className="muted">{now.steps.at(-1)?.text}</span>
        </p>
      )}
      {employee.problem && <p className="error">{t('{problem} Change it and save to start it anew.', { problem: employee.problem })}</p>}
      {employee.style && <p className="muted">{employee.style}</p>}
      <dl>
        <dt>{t('Works')}</dt>
        <dd>{t('In this shop')}</dd>
        <dt>{t('Model')}</dt>
        <dd>{model}</dd>
        <dt>{t('Provider')}</dt>
        <dd>{provider?.name ?? employee.provider}</dd>
        <dt>{t('In 24 hours')}</dt>
        <dd>
          {t('{doneToday} of {mostPerDay} wishes', { doneToday: employee.doneToday, mostPerDay: employee.mostPerDay })}
        </dd>
        <dt>{t('Here since')}</dt>
        <dd>{formatTime(employee.createdAt)}</dd>
      </dl>
      <div className="tools">
        <button type="button" className="secondary" disabled={busy} aria-label={t('Change {name}', { name: employee.name })} onClick={onEdit}>
          {t('Change')}
        </button>
        <button
          type="button"
          className="secondary"
          disabled={busy}
          aria-label={employee.isPaused ? t('Call {name} back', { name: employee.name }) : t('Give {name} a break', { name: employee.name })}
          onClick={() => void run(async () => onChanged(await api.post<Team>(`/ai-employees/${employee.id}/${employee.isPaused ? 'call-back' : 'pause'}`, {})))}
        >
          {employee.isPaused ? t('Call back') : t('Break')}
        </button>
        <button
          type="button"
          className="plain"
          disabled={busy}
          aria-label={t('Remove {name}', { name: employee.name })}
          onClick={() => confirm(t('Remove {name}{part}?', { name: employee.name, part: provider?.needsKey === false ? '' : t(' and forget the key') })) && void run(async () => onChanged(await api.post<Team>(`/ai-employees/${employee.id}/remove`, {})))}
        >
          {t('Remove')}
        </button>
      </div>
      <ErrorBox error={error} />
      {dialog}
    </section>
  )
}
