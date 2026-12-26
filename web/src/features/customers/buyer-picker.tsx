import { useEffect, useState } from 'react'
import { CustomerForm } from './customer-form'
import type { Buyer, CustomerMatch } from './types'
import { can, useUser } from '../account/user-context'
import { api } from '../../shared/api/client'
import { useLoad } from '../../shared/hooks/use-load'
import { isAmount, isLess, subtract } from '../../shared/lib/amount'
import { currencyDecimals, formatMoney, formatNumber } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field } from '../../shared/ui/field'
import { MoneyInput } from '../../shared/ui/money-input'
import { t } from '../../shared/i18n/t'

/** What the customer pays now. Undefined while the part for later makes no sense. */
export function payNow(total: string | undefined, buyer: Buyer | undefined) {
  const later = buyer?.later.trim()
  if (total === undefined || !later) return total
  const decimals = currencyDecimals()
  return !isAmount(later, decimals) || isLess(total, later, decimals) ? undefined : subtract(total, later, decimals)
}

interface Props {
  buyer?: Buyer
  onChange: (buyer?: Buyer) => void
  total?: string
  /** What points can pay at most: the price after all other discounts, before tax if the shop adds it. */
  payable?: string
  currency?: string
  /** After a refusal, the customer may owe something else than the page shows. */
  refusal: unknown
}

/** Asks who buys. Most sales need no answer, so it stays small. */
export function BuyerPicker(props: Props) {
  const [isOpen, setIsOpen] = useState(false)
  if (props.buyer) return <Chosen key={props.buyer.id} {...props} buyer={props.buyer} />
  if (!isOpen)
    return (
      <button type="button" className="plain buyer-open" onClick={() => setIsOpen(true)}>
        {t('Add a customer')}
      </button>
    )
  return (
    <Search
      onClose={() => setIsOpen(false)}
      onChoose={(found) => {
        setIsOpen(false)
        props.onChange({ id: found.id, name: found.name, later: '' })
      }}
    />
  )
}

function Search({ onChoose, onClose }: { onChoose: (customer: { id: string; name: string }) => void; onClose: () => void }) {
  const seesContacts = can(useUser(), 'ViewContacts')
  const [text, setText] = useState('')
  const [answer, setAnswer] = useState<{ words: string; all: CustomerMatch[] }>()
  const [error, setError] = useState<unknown>()
  const [isNew, setIsNew] = useState(false)
  const words = text.trim()
  // An answer to other words never counts, or Enter would choose somebody else.
  const found = answer?.words === words ? answer.all : undefined
  useEffect(() => {
    if (words.length < 2) return
    let current = true
    const timer = setTimeout(() => {
      api.get<CustomerMatch[]>(`/customers/find?text=${encodeURIComponent(words)}`).then(
        (all) => {
          if (!current) return
          setAnswer({ words, all })
          setError(undefined)
        },
        (e: unknown) => current && setError(e),
      )
    }, 250)
    return () => {
      current = false
      clearTimeout(timer)
    }
  }, [words])
  if (isNew) return <CustomerForm name={/\d{3}/.test(words) ? '' : words} onSaved={onChoose} onCancel={() => setIsNew(false)} />
  return (
    <div className="buyer" role="group" aria-label={t('Customer')}>
      <Field label={seesContacts ? t('Customer: a part of the name or phone number') : t('Customer: a part of the name, the phone number or its last 3 digits')}>
        <input
          value={text}
          autoFocus
          autoComplete="off"
          onChange={(e) => setText(e.target.value)}
          onKeyDown={(e) => {
            if (e.key !== 'Enter') return
            e.preventDefault()
            e.stopPropagation()
            if (found?.length === 1) onChoose(found[0]!)
          }}
        />
      </Field>
      {found?.map((c) => (
        <button key={c.id} type="button" className="secondary" onClick={() => onChoose(c)}>
          {c.name} <small>{c.phone}{c.group && ` · ${c.group}`}</small>
        </button>
      ))}
      {found?.length === 0 && <p className="muted">{t('Nobody has this name or number.')}</p>}
      <p>
        <button type="button" className="plain" onClick={() => setIsNew(true)}>
          {t('New customer')}
        </button>{' '}
        <button type="button" className="plain" onClick={onClose}>
          {t('Without a customer')}
        </button>
      </p>
      <ErrorBox error={error} />
    </div>
  )
}

function Chosen({ buyer, onChange, total, payable, currency, refusal }: Props & { buyer: Buyer }) {
  const user = useUser()
  const { data, error, reload } = useLoad<CustomerMatch>(`/customers/${buyer.id}/match`)
  useEffect(() => {
    if (refusal) void reload()
  }, [refusal, reload])
  const mayOwe = can(user, 'SellOnCredit') && data !== undefined && data.creditLeft !== '0'
  // As many whole points as the price has room for. The server decides again.
  const most = data && payable !== undefined && Number(data.pointWorth) > 0 ? Math.max(0, Math.min(data.points, Math.floor(Number(payable) / Number(data.pointWorth)))) : 0
  const isWrong = buyer.later.trim() !== '' && total !== undefined && payNow(total, buyer) === undefined
  return (
    <div className="buyer" role="group" aria-label={t('Customer')}>
      <p>
        <strong>{data?.name ?? buyer.name ?? '…'}</strong> <span className="muted">{data?.phone}{data?.group && ` · ${data.group}`}</span>{' '}
        <button type="button" className="plain" onClick={() => onChange()}>
          {t('Remove')}
        </button>
      </p>
      {data && data.due !== '0' && (
        <p className="warning">
          {t('Still has to pay {due}.', { due: formatMoney(data.due, currency) })} <a href={`#/pay/${buyer.id}`}>{t('Take money for it')}</a>
        </p>
      )}
      {data && data.points !== 0 && <p className="muted">{t('Has {points} points.', { points: formatNumber(String(data.points)) })}</p>}
      {data && Number(data.pointWorth) > 0 && (data.points > 0 || Boolean(buyer.points)) && (
        <label className="check">
          <input type="checkbox" checked={Boolean(buyer.points)} disabled={most === 0 && !buyer.points} onChange={(e) => onChange({ ...buyer, points: e.target.checked ? most : 0 })} />{' '}
          {buyer.points ? t('Uses {points} points', { points: formatNumber(String(buyer.points)) }) : most > 0 ? t('Use {points} points, {worth} less', { points: formatNumber(String(most)), worth: formatMoney(String(most * Number(data.pointWorth)), currency) }) : t('Use points')}
        </label>
      )}
      {(mayOwe || buyer.later) && total !== undefined && total !== '0' && (
        <Field label={t('Pays later, up to {left} (optional)', { left: formatMoney(data?.creditLeft ?? '0', currency) })} error={isWrong ? t('This has to be a part of the total.') : undefined}>
          <MoneyInput value={buyer.later} onChange={(later) => onChange({ ...buyer, later })} />
        </Field>
      )}
      {mayOwe && total !== undefined && total !== '0' && buyer.later !== total && !isLess(data.creditLeft, total, currencyDecimals()) && (
        <button type="button" className="plain" onClick={() => onChange({ ...buyer, later: total })}>
          {t('All of it later')}
        </button>
      )}
      <ErrorBox error={error} />
    </div>
  )
}
