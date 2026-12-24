import { useState } from 'react'
import { AiWays, ConnectGuide } from '../connect-guide'
import type { AiAssistant } from '../types'
import { useSensitiveAction } from '../use-sensitive-action'
import type { Configuration } from '../../configuration/types'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatTime } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'

const state = (assistant: AiAssistant) =>
  assistant.revokedAt ? 'Disconnected' : new Date(assistant.expiresAt) < new Date() ? 'Expired' : 'Connected'

export function AiAssistantsPage() {
  const assistants = useLoad<AiAssistant[]>('/ai-assistants')
  const configuration = useLoad<Configuration>('/configuration')
  const { busy, error, run, dialog } = useSensitiveAction()
  const [name, setName] = useState('')
  const [daysValid, setDaysValid] = useState('30')
  const [created, setCreated] = useState<{ name: string; key: string }>()
  const feature = configuration.data?.features.find((f) => f.key === 'ai-assistant')

  return (
    <>
      <h1>AI assistants</h1>
      <p className="muted">
        An AI assistant connects through MCP with its own key. It can read the configuration and prepare drafts. It cannot
        approve or publish them, and it sees no orders, payments or customers.
      </p>
      <AiWays here="ai-assistants" />
      <ErrorBox error={assistants.error ?? configuration.error} />
      {feature?.isEnabled === false && (
        <div className="warning" role="status">
          AI assistants are turned off, so no key works now. Turn them on under <a href="#/configuration">Configuration</a>.
        </div>
      )}
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            setCreated(undefined)
            setCreated(await api.post<{ name: string; key: string }>('/ai-assistants', { name, daysValid: Number(daysValid) }))
            setName('')
            await assistants.reload()
          })
        }}
      >
        <Field label="Name" error={fieldError(error, 'name')}>
          <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
        </Field>
        <Field label="Days until the key expires (1 to 90)" error={fieldError(error, 'daysValid')}>
          <input type="number" min={1} max={90} value={daysValid} onChange={(e) => setDaysValid(e.target.value)} required />
        </Field>
        <button disabled={busy}>Create key</button>
        <ErrorBox error={error} />
      </form>
      {dialog}
      {created && (
        <div className="success" role="status">
          <p>
            Copy the key of “{created.name}” now. It is shown only once. Give it only to the AI assistant that you want to
            connect. “How to connect” below shows where it goes.
          </p>
          <p>
            Server address: <code>{window.location.origin}/api/mcp</code>
          </p>
          <p>
            Key: <code data-testid="new-key">{created.key}</code>
          </p>
          <button type="button" className="secondary" onClick={() => setCreated(undefined)}>
            I copied it
          </button>
        </div>
      )}

      <h2>Assistants</h2>
      {assistants.data?.length === 0 && <p>No assistant is connected yet.</p>}
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Name</th>
              <th>Responsible person</th>
              <th>State</th>
              <th>Expires</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {assistants.data?.map((assistant) => (
              <tr key={assistant.id}>
                <td>{assistant.name}</td>
                <td>{assistant.responsible}</td>
                <td>{state(assistant)}</td>
                <td>{formatTime(assistant.expiresAt)}</td>
                <td>
                  {state(assistant) === 'Connected' && (
                    <button
                      type="button"
                      className="secondary"
                      disabled={busy}
                      aria-label={`Disconnect ${assistant.name}`}
                      onClick={() =>
                        void run(async () => {
                          await api.post(`/ai-assistants/${assistant.id}/revoke`)
                          await assistants.reload()
                        })
                      }
                    >
                      Disconnect
                    </button>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <ConnectGuide newKey={created?.key} />
    </>
  )
}
