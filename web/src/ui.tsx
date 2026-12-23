import type { ReactNode } from 'react'
import { ApiError, type Actor } from './api'

/** Formats a decimal string without turning it into a floating point number. */
export function formatNumber(value: string, maximumFractionDigits = 2) {
  return new Intl.NumberFormat('en', { maximumFractionDigits }).format(value as Intl.StringNumericLiteral)
}

export const formatMoney = (value: string, currency?: string) =>
  currency ? `${formatNumber(value)} ${currency}` : formatNumber(value)

export const formatTime = (value: string) =>
  new Date(value).toLocaleString('en', { dateStyle: 'medium', timeStyle: 'short' })

const actorTypes: Record<string, string> = { Human: 'person', AiAgent: 'AI agent', Integration: 'integration', System: 'system' }

export function ActorName({ actor }: { actor: Actor }) {
  return (
    <>
      {actor.name} <span className="muted">({actorTypes[actor.type] ?? actor.type})</span>
      {actor.onBehalfOf && <> for {actor.onBehalfOf}</>}
    </>
  )
}

export function ErrorBox({ error }: { error: unknown }) {
  if (!error) return null
  const fields = error instanceof ApiError ? [...new Set(Object.values(error.fields))] : []
  return (
    <div className="error" role="alert">
      {fields.length > 1 ? (
        <ul>
          {fields.map((message) => (
            <li key={message}>{message}</li>
          ))}
        </ul>
      ) : error instanceof Error ? (
        error.message
      ) : (
        'Something went wrong.'
      )}
    </div>
  )
}

export function Field({ label, error, children }: { label: string; error?: string; children: ReactNode }) {
  return (
    <label className="field">
      <span>{label}</span>
      {children}
      {error && <small className="field-error">{error}</small>}
    </label>
  )
}

export function OlderButton(props: { list: { hasOlder: boolean; busy: boolean; loadOlder: () => Promise<void> } }) {
  const { hasOlder, busy, loadOlder } = props.list
  if (!hasOlder) return null
  return (
    <p>
      <button type="button" className="secondary" disabled={busy} onClick={() => void loadOlder()}>
        Show older
      </button>
    </p>
  )
}

export const fieldError = (error: unknown, field: string) =>
  error instanceof ApiError ? error.fields[field] : undefined

export function UnansweredNotice(props: { what: string; onRetry: () => void; onDiscard: () => void }) {
  return (
    <div className="warning" role="status">
      <p>
        The server did not confirm your last {props.what}, so it may or may not be saved. Send it again: it can only be
        recorded once.
      </p>
      <button type="button" onClick={props.onRetry}>
        Send again
      </button>{' '}
      <button
        type="button"
        className="secondary"
        onClick={() => {
          if (confirm(`Forget this ${props.what}? First check in the lists whether it was saved.`)) props.onDiscard()
        }}
      >
        Forget it
      </button>
    </div>
  )
}
