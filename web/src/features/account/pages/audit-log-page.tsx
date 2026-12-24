import { useState } from 'react'
import type { AuditEntry } from '../types'
import { useLoad } from '../../../shared/hooks/use-load'
import { usePages } from '../../../shared/hooks/use-pages'
import { formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { OlderButton } from '../../../shared/ui/older-button'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

/** Loads the values only when someone asks for them. */
function EntryValues({ id }: { id: number }) {
  const [isOpen, setIsOpen] = useState(false)
  return (
    <details onToggle={(e) => setIsOpen(e.currentTarget.open)}>
      <summary>{t('Before and after')}</summary>
      {isOpen && <LoadedValues id={id} />}
    </details>
  )
}

function LoadedValues({ id }: { id: number }) {
  const { data, error } = useLoad<{ before: unknown; after: unknown }>(`/audit-log/${id}/values`)
  return error ? <ErrorBox error={error} /> : <pre>{data ? JSON.stringify(data, null, 2) : t('Loading…')}</pre>
}

export function AuditLogPage() {
  const entries = usePages<AuditEntry>('/audit-log', (e) => e.id)
  return (
    <>
      <h1>{t('Audit log')}</h1>
      <p className="muted">
        {t('Sign-ins, prices, configuration and AI assistants, newest first. Entries are never edited or deleted. Orders, payments and stock movements show who acted on their own pages.')}
      </p>
      <ErrorBox error={entries.error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Time')}</th>
              <th>{t('Who')}</th>
              <th>{t('What')}</th>
              <th>{t('Values')}</th>
            </tr>
          </thead>
          <tbody>
            {entries.items?.map((entry) => (
              <tr key={entry.id}>
                <td>{formatTime(entry.createdAt)}</td>
                <td>
                  <ActorName actor={entry.actor} />
                </td>
                <td>{say(entry.summary)}</td>
                <td>
                  {entry.hasValues && <EntryValues id={entry.id} />}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <OlderButton list={entries} />
    </>
  )
}
