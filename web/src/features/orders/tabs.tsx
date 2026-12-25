import { formatPrice, formatQuantity, isDivided, type Unit } from '../../shared/lib/units'
import { useCallback, useEffect, useRef, useState } from 'react'
import type { SaleLine } from './types'
import type { Setting } from '../configuration/types'
import { Sign } from '../../admin/sign'
import { api } from '../../shared/api/client'
import type { Decimal } from '../../shared/api/types'
import { useAction } from '../../shared/hooks/use-action'
import { useLoad } from '../../shared/hooks/use-load'
import { usePolling } from '../../shared/hooks/use-polling'
import { addAmounts, multiplyAmount } from '../../shared/lib/amounts'
import { currencyDecimals, formatClock, formatMoney, formatNumber } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { t } from '../../shared/i18n/t'

export interface TabLine {
  id: string
  variantId: string
  productName: string
  options: string
  note: string | null
  unitPrice: Decimal
  quantity: Decimal
  unit?: Unit
  /** What somebody still has to pay for. */
  open: Decimal
  orderedAt: string
}

/** What a table has ordered and not paid yet (rule 5.22). */
export interface Tab {
  id: string
  name: string
  openedAt: string
  lines: TabLine[]
}

const keyOf = (name: string) => name.trim().normalize().toLowerCase()
const isSame = (a: string, b: string) => keyOf(a) === keyOf(b)

/** The tables of the shop with what is open at them. Other counters change them too, so it looks again now and then. */
export function useTabs(locationId: string) {
  const settings = useLoad<Setting[]>('/configuration/settings')
  const valueOf = (key: string) => settings.data?.find((s) => s.key === key)?.value
  const isOn = valueOf('uses-tabs') === true
  const [tabs, setTabs] = useState<Tab[]>([])
  const [error, setError] = useState<unknown>()
  const latest = useRef(0)
  const reload = useCallback(async () => {
    // An answer that arrives late must not bring back an older state, or the tables of another location.
    const turn = ++latest.current
    if (!locationId) return setTabs([])
    try {
      const answer = await api.get<Tab[]>(`/tabs?locationId=${locationId}`)
      if (turn !== latest.current) return
      setTabs(answer)
      setError(undefined)
    } catch (e) {
      if (turn === latest.current) setError(e)
    }
  }, [locationId])
  useEffect(() => {
    setTabs([])
    void reload()
  }, [reload])
  // Tabs that were open when somebody turned it off can still be paid. A shop that never used it does not ask again.
  const isUsed = isOn || tabs.length > 0
  usePolling(reload, 15_000, isUsed)
  const names = String((isOn && valueOf('tables')) || '').split(',').map((name) => name.trim()).filter(Boolean)
  return { isOn, isUsed, tabs, names, error, reload, find: (name: string) => tabs.find((tab) => isSame(tab.name, name)) }
}

export type Tabs = ReturnType<typeof useTabs>

const openLines = (tab: Tab) => tab.lines.filter((l) => l.open !== '0')
/** Without tax and discounts, which only the sale knows. */
const worth = (tab: Tab) => addAmounts(openLines(tab).map((l) => multiplyAmount(l.unitPrice, l.open, currencyDecimals())))

/** Chooses for which table the counter writes down now. */
export function TabBar({ tabs, table, onChoose }: { tabs: Tabs; table?: string; onChoose: (table?: string) => void }) {
  const [other, setOther] = useState('')
  const all = [...tabs.names, ...tabs.tabs.map((tab) => tab.name).filter((name) => !tabs.names.some((n) => isSame(n, name)))]
  if (table && !all.some((name) => isSame(name, table))) all.push(table)
  const choose = () => {
    if (other.trim()) onChoose(tabs.find(other)?.name ?? other.trim())
    setOther('')
  }
  return (
    <div className="tables" role="group" aria-label={t('Tables')}>
      <button type="button" className="secondary" aria-pressed={!table} onClick={() => onChoose(undefined)}>
        {t('Pays at once')}
      </button>
      {all.map((name) => {
        const tab = tabs.find(name)
        return (
          <button key={name} type="button" className="secondary" aria-pressed={Boolean(table && isSame(name, table))} data-open={Boolean(tab)} onClick={() => onChoose(name)}>
            {name}
            {tab && (
              <small>
                {formatMoney(worth(tab))} · {formatClock(tab.openedAt).slice(0, 5)}
              </small>
            )}
          </button>
        )
      })}
      {tabs.isOn && <span className="table-other">
        <input
          value={other}
          maxLength={40}
          aria-label={t('Another table or a name')}
          placeholder={t('Another table')}
          onChange={(e) => setOther(e.target.value)}
          onKeyDown={(e) => {
            if (e.key !== 'Enter') return
            e.preventDefault()
            choose()
          }}
        />
        <button type="button" className="secondary" disabled={!other.trim()} onClick={choose}>
          {t('Choose')}
        </button>
      </span>}
      <ErrorBox error={tabs.error} />
    </div>
  )
}

/**
 * How much of each line the guests pay now. Undefined means everything. Once somebody pays alone, what another counter adds
 * in the meantime is not on their bill.
 */
export type Paying = Record<string, number> | undefined

/** What was weighed is paid or taken off as a whole. */
const stepOf = (line: TabLine) => (isDivided(line.unit) ? Number(line.open) : 1)

const payOf = (line: TabLine, paying: Paying) => (paying ? Math.min(paying[line.id] ?? 0, Number(line.open)) : Number(line.open))

export const readTab = (tab: Tab, paying: Paying): SaleLine[] =>
  openLines(tab).filter((l) => payOf(l, paying) > 0).map((l) => ({ variantId: l.variantId, quantity: String(payOf(l, paying)), tabLineId: l.id }))

interface LinesProps {
  tab: Tab
  paying: Paying
  onPaying: (paying: Paying) => void
  /** The counter writes down more, so nobody pays yet. */
  isAdding: boolean
  onChanged: () => void
  onMoved: (name: string) => void
}

/** What the table ordered before. */
export function TabLines({ tab, paying, onPaying, isAdding, onChanged, onMoved }: LinesProps) {
  const [removing, setRemoving] = useState('')
  const [reason, setReason] = useState('')
  const [newName, setNewName] = useState<string>()
  const { busy, error, run } = useAction()
  const change = (line: TabLine, by: number) => onPaying({ ...Object.fromEntries(openLines(tab).map((l) => [l.id, payOf(l, paying)])), [line.id]: Math.max(0, Math.min(Number(line.open), payOf(line, paying) + by * stepOf(line))) })
  const move = () =>
    void run(async () => {
      await api.post(`/tabs/${tab.id}/name`, { name: newName })
      onMoved(newName!.trim())
      setNewName(undefined)
    })
  const takeOff = (line: TabLine) =>
    void run(async () => {
      try {
        await api.post(`/tabs/${tab.id}/cancel-line`, { lineId: line.id, quantity: String(stepOf(line)), open: line.open, reason })
        setRemoving('')
        setReason('')
      } finally {
        // Also after a refusal: somebody else changed it then.
        onChanged()
      }
    })
  return (
    <>
      <div className="tab-name">
        <h2>{tab.name}</h2>
        {newName === undefined ? (
          <button type="button" className="plain" onClick={() => setNewName('')}>
            {t('Move to another table')}
          </button>
        ) : (
          <span className="table-other">
            <input autoFocus maxLength={40} aria-label={t('The new table')} value={newName} onChange={(e) => setNewName(e.target.value)} />
            <button type="button" className="secondary" disabled={busy || !newName.trim()} onClick={move}>
              {t('Move')}
            </button>
          </span>
        )}
      </div>
      <ul className="cart-lines" aria-label={t('Ordered by {name}', { name: tab.name })}>
        {openLines(tab).map((line, index, all) => {
          const plain = [line.productName, line.options].filter(Boolean).join(', ')
          // Two equal teas need two names, or nobody who listens to the page knows which one a button belongs to.
          const name = all.filter((l) => l.productName === line.productName && l.options === line.options).length > 1 ? `${plain}, ${index + 1}` : plain
          return (
            <li key={line.id}>
              <span className="letters" aria-hidden="true">{isDivided(line.unit) ? formatQuantity(line.open, line.unit) : `${formatNumber(line.open)}×`}</span>
              <div className="cart-name">
                <strong>{line.productName}</strong>
                <small className="muted">{[line.options, line.note && `“${line.note}”`, formatClock(line.orderedAt).slice(0, 5)].filter(Boolean).join(', ')}</small>
              </div>
              <span className="cart-amount">{formatPrice(line.unitPrice, line.unit)}</span>
              <button type="button" className="plain cart-remove" aria-label={isDivided(line.unit) ? t('Take {name} off', { name }) : t('Take one {name} off', { name })} aria-expanded={removing === line.id} onClick={() => setRemoving(removing === line.id ? '' : line.id)}>
                <Sign name="close" />
              </button>
              {!isAdding && (isDivided(line.unit) ? 1 : Number(line.open)) + openLines(tab).length > 2 && (
                <div className="cart-tools">
                  <span className="stepper">
                    <button type="button" className="plain" aria-label={isDivided(line.unit) ? t('Do not pay {name} now', { name }) : t('Pay one less of {name}', { name })} disabled={payOf(line, paying) === 0} onClick={() => change(line, -1)}>
                      <Sign name="minus" />
                    </button>
                    <span className="stepper-value" aria-live="polite">{formatQuantity(String(payOf(line, paying)), line.unit)}</span>
                    <button type="button" className="plain" aria-label={isDivided(line.unit) ? t('Pay {name} now', { name }) : t('Pay one more of {name}', { name })} disabled={payOf(line, paying) >= Number(line.open)} onClick={() => change(line, 1)}>
                      <Sign name="plus" />
                    </button>
                  </span>
                  <span className="muted">{t('paid now')}</span>
                </div>
              )}
              {removing === line.id && (
                <div className="cart-extras">
                  <input className="line-note" autoFocus maxLength={200} aria-label={t('Why it comes off')} placeholder={t('Why it comes off')} value={reason} onChange={(e) => setReason(e.target.value)} />
                  <button type="button" className="secondary" disabled={busy || !reason.trim()} onClick={() => takeOff(line)}>
                    {isDivided(line.unit) ? t('Take all of it off') : t('Take one off')}
                  </button>
                </div>
              )}
            </li>
          )
        })}
      </ul>
      <ErrorBox error={error} />
    </>
  )
}
