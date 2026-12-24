import { useState } from 'react'
import type { AiAssistant } from './types'
import { useSensitiveAction } from './use-sensitive-action'
import { api } from '../../shared/api/client'
import { formatTime } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

export interface ChatKey {
  name: string
  key: string
}

const isOver = (assistant: AiAssistant) => assistant.revokedAt !== null || new Date(assistant.expiresAt) < new Date()

/** Makes a key for an AI that the owner talks to. */
export function ChatForm({ onCreated }: { onCreated: (key: ChatKey) => void }) {
  const [name, setName] = useState('')
  const [daysValid, setDaysValid] = useState('30')
  const { busy, error, run, dialog } = useSensitiveAction()
  return (
    <>
      <form
        className="card narrow"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            onCreated(await api.post<ChatKey>('/ai-assistants', { name, daysValid: Number(daysValid) }))
            setName('')
          })
        }}
      >
        <Field label={t('Name')} error={fieldError(error, 'name')}>
          <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
        </Field>
        <Field label={t('Days until the key expires (1 to 90)')} error={fieldError(error, 'daysValid')}>
          <input type="number" min={1} max={90} value={daysValid} onChange={(e) => setDaysValid(e.target.value)} required />
        </Field>
        <button disabled={busy}>{t('Create key')}</button>
        <ErrorBox error={error} />
      </form>
      {/* It has a form of its own. */}
      {dialog}
    </>
  )
}

export function ChatCard({ assistant, onChanged }: { assistant: AiAssistant; onChanged: () => Promise<void> }) {
  const { busy, error, run, dialog } = useSensitiveAction()
  return (
    <section className="card" aria-label={assistant.name}>
      <h3>{assistant.name}</h3>
      <p>
        <span className="state" data-tone={isOver(assistant) ? undefined : 'good'}>
          {assistant.revokedAt ? t('Disconnected') : isOver(assistant) ? t('Key expired') : t('Connected')}
        </span>
      </p>
      <dl>
        <dt>{t('Responsible')}</dt>
        <dd>{assistant.responsible}</dd>
        <dt>{t('Key expires')}</dt>
        <dd>{formatTime(assistant.expiresAt)}</dd>
      </dl>
      {!isOver(assistant) && (
        <div className="tools">
          <button
            type="button"
            className="secondary"
            disabled={busy}
            aria-label={t('Disconnect {name}', { name: assistant.name })}
            onClick={() =>
              void run(async () => {
                await api.post(`/ai-assistants/${assistant.id}/revoke`)
                await onChanged()
              })
            }
          >
            {t('Disconnect')}
          </button>
        </div>
      )}
      <ErrorBox error={error} />
      {dialog}
    </section>
  )
}
