import { useCallback, useEffect, useRef, useState } from 'react'
import { isAllowed, SaleRules, type ConfirmedRule } from './sale-rules'
import type { AppliedRule } from './types'
import { api } from '../../shared/api/client'
import type { Decimal } from '../../shared/api/types'
import { useAction } from '../../shared/hooks/use-action'
import { usePolling } from '../../shared/hooks/use-polling'
import { addAmounts } from '../../shared/lib/amounts'
import { formatClock, formatMoney, formatNumber, shopCurrency, usesTableCodes } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { t } from '../../shared/i18n/t'

interface Waiting {
  id: string
  table: string
  sentAt: string
  lines: { productName: string; options: string; note: string | null; unitPrice: Decimal; quantity: Decimal }[]
  rules: AppliedRule[]
}

function Guests({ waiting, onAnswered }: { waiting: Waiting; onAnswered: (table?: string) => void }) {
  const [confirmed, setConfirmed] = useState<ConfirmedRule[]>([])
  const [reason, setReason] = useState<string>()
  const { busy, error, run } = useAction()
  const send = (path: string, body: object, table?: string) =>
    void run(async () => {
      try {
        await api.post(`/guest-requests/${waiting.id}/${path}`, body)
        onAnswered(table)
      } catch (e) {
        // Somebody at another counter may have answered it.
        onAnswered()
        throw e
      }
    })
  return (
    <li>
      <h3>
        {waiting.table} <small className="muted">{formatClock(waiting.sentAt).slice(0, 5)}</small>
      </h3>
      <ul className="asked">
        {waiting.lines.map((line, i) => (
          <li key={i}>
            <span>
              <strong>
                {formatNumber(line.quantity)} × {line.productName}
              </strong>
              {(line.options || line.note) && <small className="muted">{[line.options, line.note && `“${line.note}”`].filter(Boolean).join(', ')}</small>}
            </span>
            <span>{formatMoney(addAmounts(Array.from({ length: Number(line.quantity) }, () => line.unitPrice)))}</span>
          </li>
        ))}
      </ul>
      <SaleRules rules={waiting.rules} currency={shopCurrency()} confirmed={confirmed} onConfirm={setConfirmed} />
      {reason === undefined ? (
        <p className="tools">
          <button type="button" disabled={busy || !isAllowed(waiting.rules, confirmed)} onClick={() => send('accept', { confirmedRules: confirmed }, waiting.table)}>
            {t('Accept for {table}', { table: waiting.table })}
          </button>
          <button type="button" className="secondary" disabled={busy} onClick={() => setReason('')}>
            {t('Refuse')}
          </button>
        </p>
      ) : (
        <p className="tools">
          <input autoFocus maxLength={200} aria-label={t('What the guests read')} placeholder={t('What the guests read, such as “no more ice today”')} value={reason} onChange={(e) => setReason(e.target.value)} />
          <button type="button" disabled={busy || !reason.trim()} onClick={() => send('refuse', { reason })}>
            {t('Refuse')}
          </button>
          <button type="button" className="secondary" onClick={() => setReason(undefined)}>
            {t('Back')}
          </button>
        </p>
      )}
      <ErrorBox error={error} />
    </li>
  )
}

/** What guests asked for with the code on their table. Nothing happens until somebody here accepts it (rule 5.24). */
export function WaitingGuests({ locationId, onAccepted }: { locationId: string; onAccepted: (table: string) => void }) {
  const [waiting, setWaiting] = useState<Waiting[]>([])
  const [error, setError] = useState<unknown>()
  const latest = useRef(0)
  const isOn = usesTableCodes()
  const reload = useCallback(async () => {
    const turn = ++latest.current
    try {
      const answer = await api.get<Waiting[]>(`/guest-requests?locationId=${locationId}`)
      if (turn !== latest.current) return
      setWaiting(answer)
      setError(undefined)
    } catch (e) {
      if (turn === latest.current) setError(e)
    }
  }, [locationId])
  useEffect(() => {
    if (isOn) void reload()
  }, [reload, isOn])
  usePolling(reload, 8_000, isOn)
  if (!isOn) return null
  return (
    <section className="waiting-guests" aria-label={t('Guests who want to order')} aria-live="polite">
      {waiting.length > 0 && (
        <>
          <h2>{t('Guests who want to order')}</h2>
          <ul>
            {waiting.map((w) => (
              <Guests
                key={w.id}
                waiting={w}
                onAnswered={(table) => {
                  void reload()
                  if (table) onAccepted(table)
                }}
              />
            ))}
          </ul>
        </>
      )}
      <ErrorBox error={error} />
    </section>
  )
}
