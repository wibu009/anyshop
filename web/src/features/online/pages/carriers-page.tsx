import { useState } from 'react'
import { useSensitiveAction } from '../../account/use-sensitive-action'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatTime } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'

interface Carrier {
  id: string
  name: string
  createdAt: string
  lastMessageAt: string | null
  canRead: boolean
}

const addressOf = (id: string) => `${window.location.origin}/api/carriers/${id}/notify`

/** Carriers that say by themselves where the goods are. */
export function CarriersPage() {
  const carriers = useLoad<Carrier[]>('/carriers')
  const [name, setName] = useState('')
  const [secret, setSecret] = useState('')
  const [id, setId] = useState(() => crypto.randomUUID())
  const { busy, error, run, dialog } = useSensitiveAction()
  return (
    <>
      <h1>{t('Carriers')}</h1>
      <p className="muted">{t('A connected carrier reports every step of its shipments, so customers see it without your help. All others work as before: you write the steps yourself.')}</p>
      <ErrorBox error={carriers.error} />
      {carriers.data?.map((carrier) => (
        <section key={carrier.id} className="card wide">
          <h2>{carrier.name}</h2>
          <p>{carrier.lastMessageAt ? t('Last message {time}', { time: formatTime(carrier.lastMessageAt) }) : t('No message has arrived yet.')}</p>
          {!carrier.canRead && <p className="warning">{t('The key of the server changed, so it cannot read the secret of this carrier any more. Disconnect it, and connect it again.')}</p>}
          <p>
            {t('Messages go to')} <code>{addressOf(carrier.id)}</code>
          </p>
          <button
            type="button"
            className="secondary"
            disabled={busy}
            aria-label={t('Disconnect {name}', { name: carrier.name })}
            onClick={() =>
              confirm(t('Disconnect {name}? Its messages do not count any more.', { name: carrier.name })) &&
              void run(async () => {
                await api.post<void>(`/carriers/${carrier.id}/remove`)
                await carriers.reload()
              })
            }
          >
            {t('Disconnect')}
          </button>
        </section>
      ))}
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            await api.post<void>('/carriers', { id, name, secret })
            setId(crypto.randomUUID())
            setName('')
            setSecret('')
            await carriers.reload()
          })
        }}
      >
        <h2>{t('Connect a carrier')}</h2>
        <Field label={t('Name, the same as on your shipments')} error={fieldError(error, 'name')}>
          <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
        </Field>
        <Field label={t('Secret that signs the messages, at least 24 characters')} error={fieldError(error, 'secret')}>
          <input type="password" autoComplete="off" value={secret} onChange={(e) => setSecret(e.target.value)} required minLength={24} maxLength={200} />
        </Field>
        <p className="muted">{t('Whoever runs the software of the carrier needs the same secret and the address that appears here. The format of the messages is in docs/OPERATIONS.md. Large carriers have formats of their own, so they need a small translator in between.')}</p>
        <button disabled={busy}>{t('Connect the carrier')}</button>
        <ErrorBox error={error} />
      </form>
      {dialog}
    </>
  )
}
