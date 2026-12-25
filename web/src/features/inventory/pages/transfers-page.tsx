import { formatQuantity, readQuantity, roundQuantity, writeQuantity } from '../../../shared/lib/units'
import { useState } from 'react'
import { LocationSelect } from '../location-select'
import type { Location, Piece, StockLevel, Transfer } from '../types'
import { keepEnter } from '../../orders/scanner'
import { useCatalog } from '../../catalog/use-catalog'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { usePages } from '../../../shared/hooks/use-pages'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { OlderButton } from '../../../shared/ui/older-button'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'
import { t } from '../../../shared/i18n/t'

interface Line {
  variantId: string
  /** The serial number, for products that have them. */
  amount: string
}

interface SendBody {
  fromId: string
  toId: string
  note: string
  lines: { variantId: string; quantity?: string; serial?: string }[]
}

function SendForm({ onSent }: { onSent: () => void }) {
  const catalog = useCatalog()
  const locations = useLoad<Location[]>('/locations')
  const places = useLoad<{ id: string; name: string }[]>('/stock-transfers/places')
  const levels = useLoad<StockLevel[]>('/stock-levels')
  const sending = useSafeSubmit<SendBody, unknown>('transfer of goods', '/stock-transfers')
  const [fromId, setFromId] = useState('')
  const [toId, setToId] = useState('')
  const [note, setNote] = useState('')
  const [lines, setLines] = useState<Line[]>([])
  const [code, setCode] = useState('')
  const { busy: isScanning, error: scanError, run } = useAction()
  const change = (index: number, amount: string) => setLines((all) => all.map((l, i) => (i === index ? { ...l, amount } : l)))
  const add = (variantId: string) => {
    const item = catalog.find(variantId)
    if (!item) return
    const index = item.hasSerials ? -1 : lines.findIndex((l) => l.variantId === variantId)
    if (index < 0) setLines([...lines, { variantId, amount: item.hasSerials ? '' : '1' }])
    else change(index, String(Number(lines[index]!.amount || '0') + 1))
  }
  const scan = () =>
    void run(async () => {
      const wanted = code.trim()
      if (!wanted) return
      const item = catalog.stocked.find((i) => i.barcode === wanted) ?? catalog.stocked.find((i) => i.sku === wanted.toUpperCase())
      if (item) add(item.id)
      else {
        const pieces = await api.get<Piece[]>(`/stock-units?${new URLSearchParams({ inStock: 'true', serial: wanted })}`)
        const [piece, ...others] = pieces.filter((x) => x.locationId === fromId)
        if (!piece || others.length > 0) throw new Error(t('Nothing at this location has this barcode, SKU or serial number.'))
        setLines((all) => (all.some((l) => l.variantId === piece.variantId && l.amount.trim().toUpperCase() === piece.serial) ? all : [...all, { variantId: piece.variantId, amount: piece.serial }]))
      }
      setCode('')
    })
  const done = () => {
    setLines([])
    setNote('')
    void levels.reload()
    onSent()
  }
  return (
    <>
      {sending.unanswered && <UnansweredNotice what={t('delivery to another location')} onRetry={() => void sending.retry(done)} onDiscard={sending.discard} />}
      <form
        className="card wide"
        onKeyDown={keepEnter}
        onSubmit={(e) => {
          e.preventDefault()
          void sending.submit(
            { fromId, toId, note, lines: lines.map(({ variantId, amount }) => (catalog.find(variantId)?.hasSerials ? { variantId, serial: amount } : { variantId, quantity: readQuantity(amount) })) },
            done,
          )
        }}
      >
        <h2>{t('Send goods')}</h2>
        <ErrorBox error={catalog.error ?? locations.error ?? places.error ?? levels.error} />
        <div className="row">
          <LocationSelect locations={locations.data} value={fromId} onChange={setFromId} label={t('Comes from')} />
          <Field label={t('Goes to')} error={fieldError(sending.error, 'toId')}>
            <select value={toId} onChange={(e) => setToId(e.target.value)} required>
              <option value="">{t('Choose…')}</option>
              {places.data
                ?.filter((p) => p.id !== fromId)
                .map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.name}
                  </option>
                ))}
            </select>
          </Field>
        </div>
        {places.data && places.data.length < 2 && <p className="warning">{t('The shop has only one location. The owner adds another one on the page “Locations”.')}</p>}
        <div className="row">
          <Field label={t('Scan or type a barcode, SKU or serial number')} error={scanError instanceof Error ? scanError.message : undefined}>
            <input
              value={code}
              onChange={(e) => setCode(e.target.value)}
              onKeyDown={(e) => {
                if (e.key !== 'Enter') return
                e.preventDefault()
                scan()
              }}
            />
          </Field>
          <Field label={t('Add a product')}>
            <select value="" onChange={(e) => add(e.target.value)}>
              <option value="">{t('Choose…')}</option>
              {catalog.stocked.map((v) => (
                <option key={v.id} value={v.id}>
                  {v.name} ({v.sku})
                </option>
              ))}
            </select>
          </Field>
        </div>
        {lines.length > 0 && (
          <ul className="transfer-lines">
            {lines.map((line, index) => {
              const item = catalog.find(line.variantId)
              const level = levels.data?.find((l) => l.variantId === line.variantId && l.locationId === fromId)
              return (
                <li key={index}>
                  <span>
                    {item?.name}
                    <small className="muted">{t('{onHand} in stock', { onHand: formatQuantity(String(roundQuantity(Number(level?.onHand ?? '0') - Number(level?.expired ?? '0') - Number(level?.reserved ?? '0'))), item?.unit) })}</small>
                  </span>
                  <input
                    aria-label={item?.hasSerials ? t('Serial number of {name}', { name: item.name }) : t('Quantity of {name}', { name: item?.name ?? '' })}
                    value={line.amount}
                    onChange={(e) => change(index, e.target.value)}
                    inputMode={item?.hasSerials ? 'text' : 'decimal'}
                    required
                  />
                  <button type="button" className="plain" aria-label={t('Remove {name}', { name: item?.name ?? '' })} onClick={() => setLines(lines.filter((_, i) => i !== index))}>
                    ×
                  </button>
                </li>
              )
            })}
          </ul>
        )}
        <Field label={t('Note (optional)')} error={fieldError(sending.error, 'note')}>
          <input value={note} onChange={(e) => setNote(e.target.value)} maxLength={500} />
        </Field>
        <button disabled={sending.busy || sending.unanswered || isScanning || lines.length === 0}>{t('Send the goods')}</button>
        <ErrorBox error={sending.error} />
      </form>
    </>
  )
}

function TransferCard({ transfer, onChanged }: { transfer: Transfer; onChanged: () => void }) {
  const [arrived, setArrived] = useState(() => Object.fromEntries(transfer.lines.map((l) => [l.id, writeQuantity(l.quantity)])))
  const { busy, error, run } = useAction()
  // What is no number is asked as well. The server refuses it then.
  const isShort = transfer.lines.some((l) => !(Number(readQuantity(arrived[l.id] || '0')) >= Number(l.quantity)))
  const receive = (cameBack: boolean) => {
    if (isShort && !confirm(t('Something is missing. It is written off as lost. Go on?'))) return
    void run(async () => {
      await api.post(`/stock-transfers/${transfer.id}/receive`, { cameBack, arrived: transfer.lines.map((l) => ({ lineId: l.id, quantity: readQuantity(arrived[l.id] || '0') })) })
      onChanged()
    })
  }
  const canDo = transfer.canReceive || transfer.canTakeBack
  return (
    <section className="card wide" aria-label={t('{from} to {to}', { from: transfer.from, to: transfer.to })}>
      <h3>
        {transfer.from} → {transfer.to}
      </h3>
      <p className="muted">
        {t('Sent {sentAt} by', { sentAt: formatTime(transfer.sentAt) })} <ActorName actor={transfer.sentBy} />
        {transfer.note && `. ${transfer.note}`}
      </p>
      <ul className="transfer-lines">
        {transfer.lines.map((line) => (
          <li key={line.id}>
            <span>
              {line.name}
              <small className="muted">{line.serial ?? t('{quantity} sent', { quantity: formatQuantity(line.quantity) })}</small>
            </span>
            {canDo && !line.serial && (
              <input aria-label={t('How many of {name} arrived', { name: line.name })} value={arrived[line.id]} inputMode="decimal" onChange={(e) => setArrived({ ...arrived, [line.id]: e.target.value })} />
            )}
            {canDo && line.serial && (
              <label>
                <input type="checkbox" checked={arrived[line.id] === '1'} onChange={(e) => setArrived({ ...arrived, [line.id]: e.target.checked ? '1' : '0' })} /> {t('It is here')}
              </label>
            )}
          </li>
        ))}
      </ul>
      {canDo && (
        <div className="tools">
          {transfer.canReceive && (
            <button type="button" disabled={busy} onClick={() => receive(false)}>
              {t('Received at {to}', { to: transfer.to })}
            </button>
          )}
          {transfer.canTakeBack && (
            <button type="button" className="secondary" disabled={busy} onClick={() => receive(true)}>
              {t('Came back to {from}', { from: transfer.from })}
            </button>
          )}
        </div>
      )}
      <ErrorBox error={error} />
    </section>
  )
}

function Finished() {
  const transfers = usePages<Transfer>('/stock-transfers', (x) => x.id)
  const closed = transfers.items?.filter((x) => x.closedAt)
  if (!closed || closed.length === 0) return <ErrorBox error={transfers.error} />
  return (
    <>
      <h2>{t('Finished')}</h2>
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Sent')}</th>
              <th>{t('Way')}</th>
              <th>{t('Goods')}</th>
              <th>{t('Result')}</th>
            </tr>
          </thead>
          <tbody>
            {closed.map((x) => {
              const lost = x.lines.filter((l) => l.arrived !== l.quantity)
              return (
                <tr key={x.id}>
                  <td>{formatTime(x.sentAt)}</td>
                  <td>
                    {x.from} → {x.to}
                  </td>
                  <td>{x.lines.map((l) => (l.serial ? `${l.name}, ${l.serial}` : `${formatQuantity(l.quantity)} × ${l.name}`)).join('; ')}</td>
                  <td>
                    {x.cameBack ? t('Came back#goods') : t('Arrived')}
                    {lost.length > 0 && <div className="muted">{t('Lost: {goods}', { goods: lost.map((l) => `${formatQuantity(String(roundQuantity(Number(l.quantity) - Number(l.arrived ?? '0'))))} × ${l.name}`).join('; ') })}</div>}
                  </td>
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>
      <OlderButton list={transfers} />
    </>
  )
}

/** Goods that go from one location to another. */
export function TransfersPage() {
  const open = useLoad<Transfer[]>('/stock-transfers?open=true')
  const [round, setRound] = useState(0)
  const changed = () => {
    void open.reload()
    setRound((n) => n + 1)
  }
  return (
    <>
      <h1>{t('Move goods')}</h1>
      <p className="muted">{t('Goods leave the stock when somebody sends them, and count at the other location when somebody there receives them. In between, nobody can sell them.')}</p>
      <ErrorBox error={open.error} />
      {open.data && open.data.length > 0 && <h2>{t('On the way#goods')}</h2>}
      {open.data?.map((transfer) => (
        <TransferCard key={transfer.id} transfer={transfer} onChanged={changed} />
      ))}
      <SendForm onSent={changed} />
      <Finished key={round} />
    </>
  )
}
