import { useState } from 'react'
import { AiWays } from '../connect-guide'
import { useSensitiveAction } from '../use-sensitive-action'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatTime } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'

interface Provider {
  key: string
  name: string
  /** Null if the owner enters it. */
  address: string | null
  keysPage: string | null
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

interface Team {
  canKeepSecrets: boolean
  providers: Provider[]
  designers: Employee[]
}

const otherModel = 'other'
const styles = ['Calm and tidy. Few words, much space.', 'Loves bright colors and short jokes. Good for events.', 'Careful with texts: simple words, no exaggeration.']

function EmployeeForm({ team, employee, onSaved, onCancel }: { team: Team; employee?: Employee; onSaved: (team: Team) => void; onCancel: () => void }) {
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
    setLoaded(undefined)
    setModel(next.models[0]?.id ?? '')
    setIsTyping(next.models.length === 0)
  }
  return (
    <>
      <form
        className="card narrow"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => onSaved(await api.put<Team>(`/ai-employees/${id}`, { ...access, name, style, model, mostPerDay: Number(mostPerDay) })))
        }}
      >
        <h2>{employee ? `Change ${employee.name}` : 'Employ an AI'}</h2>
        <Field label="Name" error={fieldError(error, 'name')}>
          <input value={name} onChange={(e) => setName(e.target.value)} maxLength={60} placeholder="Mai" required />
        </Field>
        <Field label="Provider" error={fieldError(error, 'provider')}>
          <select value={provider.key} onChange={(e) => choose(team.providers.find((p) => p.key === e.target.value)!)}>
            {team.providers.map((p) => (
              <option key={p.key} value={p.key}>
                {p.name}
              </option>
            ))}
          </select>
        </Field>
        {isTyped && (
          <Field label="Address" error={fieldError(error, 'address')}>
            <input value={address} onChange={(e) => setAddress(e.target.value)} placeholder="https://openrouter.ai/api/v1" required />
          </Field>
        )}
        <Field label="Key" error={fieldError(error, 'key')}>
          <input type="password" autoComplete="off" value={key} onChange={(e) => setKey(e.target.value)} placeholder={keepsKey ? 'Saved. Leave it empty to keep it.' : ''} required={!keepsKey} />
        </Field>
        {provider.keysPage && (
          <p className="muted">
            You make one at{' '}
            <a href={provider.keysPage} target="_blank" rel="noopener noreferrer">
              {new URL(provider.keysPage).host}
            </a>
            . Set a monthly limit there, too.
          </p>
        )}
        <Field label="Model" error={fieldError(error, 'model')}>
          <select
            value={isTyping ? otherModel : model}
            onChange={(e) => {
              setIsTyping(e.target.value === otherModel)
              setModel(e.target.value === otherModel ? '' : e.target.value)
            }}
          >
            {provider.models.length > 0 && (
              <optgroup label="Well known">
                {provider.models.map((m) => (
                  <option key={m.id} value={m.id}>
                    {m.name}: {m.fits.toLowerCase()}
                  </option>
                ))}
              </optgroup>
            )}
            {loaded && (
              <optgroup label="All of your key">
                {loaded
                  .filter((m) => !provider.models.some((known) => known.id === m))
                  .map((m) => (
                    <option key={m}>{m}</option>
                  ))}
              </optgroup>
            )}
            <option value={otherModel}>Type another one…</option>
          </select>
        </Field>
        {isTyping && (
          <Field label="Name of the model">
            <input value={model} onChange={(e) => setModel(e.target.value)} maxLength={100} required />
          </Field>
        )}
        <p>
          <button type="button" className="secondary" disabled={busy || (!key && !keepsKey)} onClick={() => void run(async () => setLoaded(await api.post<string[]>('/ai-employees/models', { ...access, id })))}>
            {loaded ? `${loaded.length} models loaded` : 'Load all models of this key'}
          </button>
        </p>
        <Field label="How it works (optional)" error={fieldError(error, 'style')}>
          <textarea rows={3} maxLength={500} value={style} onChange={(e) => setStyle(e.target.value)} placeholder={styles[team.designers.length % styles.length]} />
        </Field>
        <Field label="Wishes in a day, at most" error={fieldError(error, 'mostPerDay')}>
          <input type="number" min={1} max={200} value={mostPerDay} onChange={(e) => setMostPerDay(e.target.value)} required />
        </Field>
        <div className="tools">
          <button disabled={busy}>{busy ? 'Trying it…' : 'Try it and save'}</button>
          <button type="button" className="secondary" onClick={onCancel}>
            Back
          </button>
        </div>
        <ErrorBox error={error} />
      </form>
      {/* It has a form of its own. */}
      {dialog}
    </>
  )
}

function EmployeeCard({ employee, team, onEdit, onChanged }: { employee: Employee; team: Team; onEdit: () => void; onChanged: (team: Team) => void }) {
  const { busy, error, run, dialog } = useSensitiveAction()
  const provider = team.providers.find((p) => p.key === employee.provider)
  const model = provider?.models.find((m) => m.id === employee.model)?.name ?? employee.model
  const isDone = employee.doneToday >= employee.mostPerDay
  const [state, tone] = employee.problem ? ['Cannot work', 'bad'] : employee.isPaused ? ['On a break', undefined] : isDone ? ['Done for today', 'wait'] : ['At work', 'good']
  return (
    <section className="card" aria-label={employee.name}>
      <h3>{employee.name}</h3>
      <p>
        <span className="state" data-tone={tone}>
          {state}
        </span>
      </p>
      {employee.problem && <p className="error">{employee.problem} Change it and save to start it anew.</p>}
      {employee.style && <p className="muted">{employee.style}</p>}
      <dl>
        <dt>Model</dt>
        <dd>{model}</dd>
        <dt>Provider</dt>
        <dd>{provider?.name ?? employee.provider}</dd>
        <dt>In 24 hours</dt>
        <dd>
          {employee.doneToday} of {employee.mostPerDay} wishes
        </dd>
        <dt>Here since</dt>
        <dd>{formatTime(employee.createdAt)}</dd>
      </dl>
      <div className="tools">
        <button type="button" className="secondary" disabled={busy} aria-label={`Change ${employee.name}`} onClick={onEdit}>
          Change
        </button>
        <button
          type="button"
          className="secondary"
          disabled={busy}
          aria-label={employee.isPaused ? `Call ${employee.name} back` : `Give ${employee.name} a break`}
          onClick={() => void run(async () => onChanged(await api.post<Team>(`/ai-employees/${employee.id}/pause`, { isPaused: !employee.isPaused })))}
        >
          {employee.isPaused ? 'Call back' : 'Break'}
        </button>
        <button
          type="button"
          className="plain"
          disabled={busy}
          aria-label={`Remove ${employee.name}`}
          onClick={() => confirm(`Remove ${employee.name} and forget the key?`) && void run(async () => onChanged(await api.post<Team>(`/ai-employees/${employee.id}/remove`, {})))}
        >
          Remove
        </button>
      </div>
      <ErrorBox error={error} />
      {dialog}
    </section>
  )
}

/** AIs with a name and a key. They do what people ask for on the tab "Ask AI", without another computer. */
export function AiEmployeesPage() {
  const loading = useLoad<Team>('/ai-employees')
  const [changed, setChanged] = useState<Team>()
  const [editing, setEditing] = useState<string>()
  const team = changed ?? loading.data
  const done = (next?: Team) => {
    if (next) setChanged(next)
    setEditing(undefined)
  }
  return (
    <>
      <h1>AI employees</h1>
      <p className="muted">
        Give an AI a name and the key of its provider, and it does what people ask for on the tab “Ask AI” in the <a href="#/design">designer</a>. Employ several: a strong one for big changes, a cheap
        one for small ones. All of them only change drafts, and a person publishes.
      </p>
      <AiWays here="ai-employees" />
      <ErrorBox error={loading.error} />
      {team && !team.canKeepSecrets && <p className="warning">The server cannot keep a key yet. Whoever runs it has to set Secrets:Key first.</p>}
      {team && editing === undefined && (
        <>
          {team.canKeepSecrets && (
            <button type="button" onClick={() => setEditing('new')}>
              Employ an AI
            </button>
          )}
          <div className="team">
            {team.designers.map((d) => (
              <EmployeeCard key={d.id} employee={d} team={team} onEdit={() => setEditing(d.id)} onChanged={done} />
            ))}
          </div>
        </>
      )}
      {team && editing !== undefined && <EmployeeForm key={editing} team={team} employee={team.designers.find((d) => d.id === editing)} onSaved={done} onCancel={() => done()} />}
      <h2>Good to know</h2>
      <ul>
        <li>The provider sends you the bill for every wish. How much depends on the model, so try a few and look at it there.</li>
        <li>They work for the shop and for nothing else. A wish such as “write me a program” gets a no after one question.</li>
        <li>The provider gets the wish, the design of the web shop, the names of your kinds of products and the descriptions of your pictures. It gets no customers, orders, costs or stock.</li>
        <li>These AIs cannot see the page. They are good at colors, texts and the order of things. An AI that also looks at pictures of the page needs a <a href="#/ai-workers">computer of its own</a>.</li>
      </ul>
    </>
  )
}
