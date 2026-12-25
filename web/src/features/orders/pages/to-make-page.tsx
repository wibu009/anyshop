import { useCallback, useEffect, useRef, useState } from 'react'
import { receiptWidth } from '../receipt'
import type { Setting } from '../../configuration/types'
import { LocationSelect } from '../../inventory/location-select'
import type { Location } from '../../inventory/types'
import { api } from '../../../shared/api/client'
import type { Decimal } from '../../../shared/api/types'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { usePolling } from '../../../shared/hooks/use-polling'
import { formatClock, formatNumber, formatTime } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'

/** One round of a table, or one order. */
interface ToMake {
  id: string
  kind: 'Table' | 'Counter' | 'Online'
  /** The table, or the number of the order. */
  name: string
  orderedAt: string
  lines: { productName: string; options: string; note: string | null; quantity: Decimal; hasHiddenNote: boolean }[]
}

const pause = 5_000
/** After this many minutes, somebody waits for a long time. */
const long = 10

const kinds: Record<ToMake['kind'], string> = { Table: t('Table'), Counter: t('Counter'), Online: t('Web order') }

function Lines({ lines }: Pick<ToMake, 'lines'>) {
  return (
    <ul>
      {lines.map((line, index) => (
        <li key={index}>
          <strong>
            {formatNumber(line.quantity)} × {line.productName}
          </strong>
          {line.options && <div>{line.options}</div>}
          {line.note && <div className="ticket-note">“{line.note}”</div>}
          {line.hasHiddenNote && <div className="ticket-note">{t('The customer left a note. Ask somebody who works with online orders.')}</div>}
        </li>
      ))}
    </ul>
  )
}

/** What somebody has to make, on a tablet or a screen at the bar (rule 5.23). */
export function ToMakePage() {
  const locations = useLoad<Location[]>('/locations')
  const [locationId, setLocationId] = useState('')
  const [tickets, setTickets] = useState<ToMake[]>()
  const [problem, setProblem] = useState<unknown>()
  const [now, setNow] = useState(() => Date.now())
  const [last, setLast] = useState<ToMake>()
  const [printed, setPrinted] = useState<ToMake>()
  const { busy, error, run } = useAction()
  const paper = useLoad<Setting[]>('/configuration/settings').data?.find((s) => s.key === 'receipt-paper')?.value

  const latest = useRef(0)
  const load = useCallback(async () => {
    if (!locationId) return
    const turn = ++latest.current
    try {
      const answer = await api.get<ToMake[]>(`/making?locationId=${locationId}`)
      if (turn !== latest.current) return
      setTickets(answer)
      setNow(Date.now())
      setProblem(undefined)
    } catch (e) {
      if (turn === latest.current) setProblem(e)
    }
  }, [locationId])
  useEffect(() => {
    setTickets(undefined)
    setLast(undefined)
    void load()
  }, [load])
  usePolling(load, pause, locationId !== '')

  // The slip has to be on the page before the browser prints it.
  useEffect(() => {
    if (printed) window.print()
  }, [printed])

  const mark = (ticket: ToMake, isMade: boolean) =>
    void run(async () => {
      await api.post(`/making/${ticket.id}/${isMade ? 'made' : 'not-made'}`, {})
      setLast(isMade ? ticket : undefined)
      await load()
    })

  return (
    <>
      <div className="no-print">
        <h1>{t('To make')}</h1>
        <div className="making-top">
          <LocationSelect locations={locations.data} value={locationId} onChange={setLocationId} />
          {last && (
            <button type="button" className="secondary" disabled={busy} onClick={() => mark(last, false)}>
              {t('Bring {name} back', { name: last.name })}
            </button>
          )}
        </div>
        <ErrorBox error={problem ?? error ?? locations.error} />
        {tickets?.length === 0 && <p className="muted">{t('Everything is made. New orders appear here by themselves.')}</p>}
        <p className="spoken" role="status">
          {tickets && t('{count} to make', { count: tickets.length })}
        </p>
        <div className="tickets">
          {tickets?.map((ticket) => {
            const minutes = Math.max(0, Math.floor((now - new Date(ticket.orderedAt).getTime()) / 60_000))
            return (
              <article key={ticket.id} className="ticket" data-late={ticket.kind !== 'Online' && minutes >= long} aria-label={ticket.name}>
                <header>
                  <small>{kinds[ticket.kind]}</small>
                  <h2>{ticket.name}</h2>
                  <span>
                    {/* A web order is for a day that the customer sees, so minutes say nothing. */}
                    {ticket.kind === 'Online' ? formatTime(ticket.orderedAt) : <>{formatClock(ticket.orderedAt).slice(0, 5)} · {t('{minutes} min', { minutes })}</>}
                  </span>
                </header>
                <Lines lines={ticket.lines} />
                <footer>
                  <button type="button" disabled={busy} onClick={() => mark(ticket, true)}>
                    {t('Made')}
                  </button>
                  <button type="button" className="secondary" onClick={() => setPrinted({ ...ticket })}>
                    {t('Print')}
                  </button>
                </footer>
              </article>
            )
          })}
        </div>
      </div>
      {printed && (
        <article className="print-only ticket-slip" style={{ width: receiptWidth(String(paper ?? '')) }}>
          <h2>{printed.name}</h2>
          <p>{formatClock(printed.orderedAt).slice(0, 5)}</p>
          <Lines lines={printed.lines} />
        </article>
      )}
    </>
  )
}
