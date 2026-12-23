import type { AuditEntry } from '../types'
import { usePages } from '../../../shared/hooks/use-pages'
import { formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { OlderButton } from '../../../shared/ui/older-button'

export function AuditLogPage() {
  const entries = usePages<AuditEntry>('/audit-log', (e) => e.id)
  return (
    <>
      <h1>Audit log</h1>
      <p className="muted">
        Sign-ins, prices, configuration and AI assistants, newest first. Entries are never edited or deleted. Orders,
        payments and stock movements show who acted on their own pages.
      </p>
      <ErrorBox error={entries.error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Time</th>
              <th>Who</th>
              <th>What</th>
              <th>Values</th>
            </tr>
          </thead>
          <tbody>
            {entries.items?.map((entry) => (
              <tr key={entry.id}>
                <td>{formatTime(entry.createdAt)}</td>
                <td>
                  <ActorName actor={entry.actor} />
                </td>
                <td>{entry.summary}</td>
                <td>
                  {(entry.before !== null || entry.after !== null) && (
                    <details>
                      <summary>Before and after</summary>
                      <pre>{JSON.stringify({ before: entry.before, after: entry.after }, null, 2)}</pre>
                    </details>
                  )}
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
