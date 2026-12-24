import { useState } from 'react'
import { useSensitiveAction } from '../../account/use-sensitive-action'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'

type Provider = 'Anthropic' | 'OpenAi' | 'Compatible'

interface Designer {
  provider: Provider | null
  address: string | null
  model: string | null
  mostPerDay: number
  canKeepSecrets: boolean
  doneToday: number
  /** Why it does not work, although it is set up. */
  problem: string | null
}

/** Where people get a key, and a model to begin with. They can type any other. */
const providers: Record<Provider, { name: string; keys?: string; model: string }> = {
  Anthropic: { name: 'Claude (Anthropic)', keys: 'https://platform.claude.com/settings/keys', model: 'claude-opus-5-6' },
  OpenAi: { name: 'OpenAI', keys: 'https://platform.openai.com/api-keys', model: '' },
  Compatible: { name: 'Another one that works like OpenAI', model: '' },
}

function SetUp({ designer, onChange }: { designer: Designer; onChange: () => Promise<void> }) {
  const [provider, setProvider] = useState<Provider>(designer.provider ?? 'Anthropic')
  const [address, setAddress] = useState(designer.address ?? '')
  const [model, setModel] = useState(designer.model ?? providers.Anthropic.model)
  const [key, setKey] = useState('')
  const [mostPerDay, setMostPerDay] = useState(String(designer.mostPerDay))
  const { busy, error, run, dialog } = useSensitiveAction()
  const keepsKey = designer.provider === provider && (designer.address ?? '') === (provider === 'Compatible' ? address : '')
  const { keys } = providers[provider]
  return (
    <>
      <form
        className="narrow"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            await api.put('/ai-designer', { provider, address: provider === 'Compatible' ? address.trim() : null, model, key: key || null, mostPerDay: Number(mostPerDay) })
            setKey('')
            await onChange()
          })
        }}
      >
        <Field label="Provider" error={fieldError(error, 'provider')}>
          <select
            value={provider}
            onChange={(e) => {
              const next = e.target.value as Provider
              setProvider(next)
              setModel(next === designer.provider ? (designer.model ?? '') : providers[next].model)
            }}
          >
            {Object.entries(providers).map(([value, { name }]) => (
              <option key={value} value={value}>
                {name}
              </option>
            ))}
          </select>
        </Field>
        {provider === 'Compatible' && (
          <Field label="Address" error={fieldError(error, 'address')}>
            <input value={address} onChange={(e) => setAddress(e.target.value)} placeholder="https://openrouter.ai/api/v1" required />
          </Field>
        )}
        <Field label="Key" error={fieldError(error, 'key')}>
          <input type="password" autoComplete="off" value={key} onChange={(e) => setKey(e.target.value)} placeholder={keepsKey ? 'Saved. Leave it empty to keep it.' : ''} required={!keepsKey} />
        </Field>
        {keys && (
          <p className="muted">
            You make one at <a href={keys} target="_blank" rel="noopener noreferrer">{new URL(keys).host}</a>. Set a monthly limit there, too.
          </p>
        )}
        <Field label="Model" error={fieldError(error, 'model')}>
          <input value={model} onChange={(e) => setModel(e.target.value)} maxLength={100} required />
        </Field>
        <Field label="Wishes in a day, at most" error={fieldError(error, 'mostPerDay')}>
          <input type="number" min={1} max={200} value={mostPerDay} onChange={(e) => setMostPerDay(e.target.value)} required />
        </Field>
        <button disabled={busy}>{busy ? 'Trying it…' : 'Try it and save'}</button>
        {designer.provider && (
          <button
            type="button"
            className="plain"
            disabled={busy}
            onClick={() => confirm('Remove the AI designer and forget its key?') && void run(async () => (await api.post('/ai-designer/remove', {}), await onChange()))}
          >
            Remove
          </button>
        )}
      </form>
      <ErrorBox error={error} />
      {dialog}
    </>
  )
}

/** The owner enters the key of an AI provider, and "Ask AI" in the designer works without another computer. */
export function AiDesignerPage() {
  const { data, error, reload } = useLoad<Designer>('/ai-designer')
  return (
    <>
      <h1>AI designer</h1>
      <p className="muted">
        With the key of an AI provider, this server does what people ask for on the tab “Ask AI” in the designer. The AI only changes drafts, and a person publishes them.
      </p>
      <ErrorBox error={error} />
      {data?.problem && <p className="error">The AI designer does not work. {data.problem} Saving this page starts it anew.</p>}
      {data?.provider && !data.problem && (
        <p className="success" role="status">
          It works with {providers[data.provider].name}, {data.model}. {data.doneToday} of {data.mostPerDay} wishes in the last 24 hours.
        </p>
      )}
      {data && !data.canKeepSecrets && <p className="warning">The server cannot keep a key yet. Whoever runs it has to set Secrets:Key first.</p>}
      {data?.canKeepSecrets && <SetUp key={`${data.provider} ${data.model} ${data.address} ${data.mostPerDay}`} designer={data} onChange={reload} />}
      <h2>Good to know</h2>
      <ul>
        <li>The provider sends you the bill for every wish. How much depends on the model, so try a few and look at it there.</li>
        <li>The provider gets the wish, the design of the web shop, the names of your kinds of products and the descriptions of your pictures. It gets no customers, orders, costs or stock.</li>
        <li>This AI cannot see the page. It is good at colors, texts and the order of things. For an AI that also looks at pictures of the page, run an <a href="#/ai-workers">AI worker</a> on a computer.</li>
      </ul>
    </>
  )
}
