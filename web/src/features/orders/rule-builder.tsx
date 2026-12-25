import { useEffect, useMemo, useState, type ReactNode } from 'react'
import { useCatalog } from '../catalog/use-catalog'
import { createDraft } from '../configuration/create-draft'
import { weekDays, type RuleCondition, type RuleEffect, type RuleGoods, type RuleValue } from '../offline/rules'
import { api } from '../../shared/api/client'
import type { Decimal } from '../../shared/api/types'
import { useAction } from '../../shared/hooks/use-action'
import { formatMoney, formatTime, shopCurrency } from '../../shared/lib/format'
import { toKey } from '../../shared/lib/key'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'
import { say } from '../../shared/i18n/say'

interface Trial {
  sentence: string | null
  problems: Record<string, string>
  orders: number
  hits: number
  discount: Decimal | null
  examples: { orderId: string; number: string; at: string; total: Decimal; discount: Decimal }[]
}

type Catalog = ReturnType<typeof useCatalog>

/** Two products can have the same name. */
const labelOf = (product: { name: string; variants: { sku: string }[] }) => `${product.name} (${product.variants[0]?.sku ?? ''})`

/** Only one of the two, so a rule never says something that contradicts itself. */
function Goods({ label, value, onChange, catalog, everything }: { label: string; value: RuleGoods; onChange: (goods: RuleGoods) => void; catalog: Catalog; everything: string }) {
  const [isOne, setIsOne] = useState(value.product !== undefined)
  const name = (id?: string) => {
    const product = catalog.products?.find((p) => p.id === id)
    return product ? labelOf(product) : ''
  }
  const [typed, setTyped] = useState<string>()
  return (
    <div className="rule-goods">
      <select
        aria-label={label}
        value={isOne ? 'one' : value.kind ? `kind:${value.kind}` : ''}
        onChange={(e) => {
          const choice = e.target.value
          setIsOne(choice === 'one')
          setTyped(undefined)
          onChange(choice.startsWith('kind:') ? { kind: choice.slice(5) } : {})
        }}
      >
        <option value="">{everything}</option>
        {catalog.types?.map((type) => (
          <option key={type.key} value={`kind:${type.key}`}>
            {type.name}
          </option>
        ))}
        {value.kind && !catalog.types?.some((t) => t.key === value.kind) && <option value={`kind:${value.kind}`}>{value.kind}</option>}
        <option value="one">{t('One product…')}</option>
      </select>
      {isOne && (
        <>
          <input
            aria-label={t('{label}: product', { label })}
            list="rule-products"
            placeholder={t('Type a name')}
            value={typed ?? name(value.product)}
            required
            // Otherwise a half typed name would mean all goods.
            ref={(input) => input?.setCustomValidity(value.product ? '' : t('Choose a product from the list.'))}
            onChange={(e) => {
              setTyped(e.target.value)
              const found = catalog.products?.find((p) => labelOf(p) === e.target.value)
              onChange(found ? { product: found.id } : {})
            }}
          />
        </>
      )}
    </div>
  )
}

function NumberInput({ label, value, onChange, ...limits }: { label: string; value?: number; onChange: (value?: number) => void; min?: number; max?: number; step?: number | 'any' }) {
  return <input type="number" aria-label={label} value={value ?? ''} onChange={(e) => onChange(e.target.value === '' ? undefined : Number(e.target.value))} min={0} step="any" {...limits} />
}

function Part({ word, children }: { word: string; children: ReactNode }) {
  return (
    <section className="rule-part">
      <h2>{word}</h2>
      <div>{children}</div>
    </section>
  )
}

const facts = { amount: t('price together'), pieces: t('pieces'), products: t('different products') }
const effects: Record<RuleEffect['do'], string> = {
  percent: t('a percentage off'), amount: t('an amount off'), cheapestFree: t('the cheapest piece is free'), freeDelivery: t('the delivery is free'), refuse: t('do not sell it'), confirm: t('ask to confirm something'), remind: t('show a reminder'),
}
const dayNames: Record<string, string> = { mon: t('Mon'), tue: t('Tue'), wed: t('Wed'), thu: t('Thu'), fri: t('Fri'), sat: t('Sat'), sun: t('Sun') }
const week = [...weekDays.slice(1), 'sun']

/** Empty fields are not a part of the rule. */
function clean(rule: RuleValue): RuleValue {
  const entries = Object.entries(rule).filter(([, value]) => value !== '' && value !== undefined && value !== false && !(Array.isArray(value) && value.length === 0))
  return Object.fromEntries(entries) as unknown as RuleValue
}

const firstEffect = (kind: RuleEffect['do'], goods: RuleGoods): RuleEffect =>
  kind === 'percent' ? { do: kind, percent: 10, ...goods } : kind === 'amount' ? { do: kind, ...goods } : kind === 'cheapestFree' ? { do: kind, every: 3, ...goods } : kind === 'freeDelivery' ? { do: kind } : { do: kind, text: '' }

/** Puts a rule together like a sentence: when, if, then. The server says it in words and tries it on the last orders. */
export function RuleBuilder({ ruleKey, start, taken, onCancel }: { ruleKey?: string; start: RuleValue; taken: string[]; onCancel: () => void }) {
  const catalog = useCatalog()
  const [rule, setRule] = useState(start)
  const [trial, setTrial] = useState<Trial>()
  const { busy, error, run } = useAction()
  const change = (part: Partial<RuleValue>) => setRule((now) => ({ ...now, ...part }))
  const value = useMemo(() => clean(rule), [rule])
  const conditions = rule.if ?? []
  // Every condition keeps its fields when another one goes away.
  const [ids, setIds] = useState(() => (start.if ?? []).map(() => crypto.randomUUID()))
  const setCondition = (index: number, next?: RuleCondition) => {
    if (!next) setIds((all) => all.filter((_, i) => i !== index))
    change({ if: next ? conditions.map((c, i) => (i === index ? next : c)) : conditions.filter((_, i) => i !== index) })
  }
  const { then } = rule
  const isDiscount = then.do === 'percent' || then.do === 'amount' || then.do === 'cheapestFree'
  const currency = shopCurrency()

  useEffect(() => {
    let current = true
    const timer = setTimeout(() => {
      api.post<Trial>(`/rules/try${ruleKey ? `?key=${encodeURIComponent(ruleKey)}` : ''}`, value).then(
        (t) => current && setTrial(t),
        () => current && setTrial(undefined),
      )
    }, 400)
    return () => {
      current = false
      clearTimeout(timer)
    }
  }, [value, ruleKey])

  const problems = Object.entries(trial?.problems ?? {})
  return (
    <form
      className="rule-builder"
      onSubmit={(e) => {
        e.preventDefault()
        void run(() => createDraft(t('{part} the rule “{name}”', { part: ruleKey ? t('Change') : t('Add'), name: rule.name }).slice(0, 200), [{ section: 'rules', key: ruleKey ?? toKey(rule.name, taken, 'rule'), value: { ...value } }]))
      }}
    >
      <datalist id="rule-products">{catalog.products?.map((p) => <option key={p.id} value={labelOf(p)} />)}</datalist>
      <div className="rule-form">
        <Field label={t('Name. Customers read it on the receipt.')}>
          <input value={rule.name} onChange={(e) => change({ name: e.target.value })} maxLength={80} required placeholder={t('Buy 2, get 1 free')} />
        </Field>
        <Part word={t('When')}>
          <Field label={t('Where')}>
            <select value={rule.where ?? 'everywhere'} onChange={(e) => change({ where: e.target.value as RuleValue['where'] })}>
              <option value="everywhere">{t('Everywhere')}</option>
              <option value="counter">{t('At the counter')}</option>
              <option value="web">{t('In the web shop')}</option>
            </select>
          </Field>
          <fieldset className="rule-days">
            <legend>{t('Days. None means every day.')}</legend>
            {week.map((day) => (
              <button
                key={day}
                type="button"
                className="secondary"
                aria-pressed={rule.days?.includes(day) ?? false}
                onClick={() => change({ days: week.filter((d) => (d === day ? !rule.days?.includes(d) : rule.days?.includes(d))) })}
              >
                {dayNames[day]}
              </button>
            ))}
          </fieldset>
          <div className="rule-row">
            <Field label={t('From (time)')}>
              <input type="time" value={rule.after ?? ''} onChange={(e) => change({ after: e.target.value })} />
            </Field>
            <Field label={t('To (time)')}>
              <input type="time" value={rule.before ?? ''} onChange={(e) => change({ before: e.target.value })} />
            </Field>
            <Field label={t('First day')}>
              <input type="date" value={rule.from ?? ''} onChange={(e) => change({ from: e.target.value })} />
            </Field>
            <Field label={t('Last day')}>
              <input type="date" value={rule.to ?? ''} onChange={(e) => change({ to: e.target.value })} />
            </Field>
          </div>
        </Part>
        {(isDiscount || then.do === 'freeDelivery') && (
          <Part word={t('For whom')}>
            <div className="rule-row">
              <Field label={t('Code. Empty means everybody.')}>
                <input value={rule.code ?? ''} maxLength={30} pattern="[A-Za-z0-9\-]{3,30}" title={t('3 to 30 letters from A to Z, digits and hyphens')} onChange={(e) => change({ code: e.target.value.toUpperCase(), ...(!e.target.value && { uses: undefined, usesPerCustomer: undefined }) })} />
              </Field>
              {rule.code && (
                <>
                  <Field label={t('Orders in total')}>
                    <NumberInput label={t('Orders in total')} value={rule.uses} min={1} step={1} onChange={(uses) => change({ uses })} />
                  </Field>
                  <Field label={t('Orders of one customer')}>
                    <NumberInput label={t('Orders of one customer')} value={rule.usesPerCustomer} min={1} step={1} onChange={(usesPerCustomer) => change({ usesPerCustomer })} />
                  </Field>
                </>
              )}
            </div>
            {rule.code && <p className="muted">{t('Customers type it in the cart, and cashiers at the counter. A till without a connection does not know codes. One customer is one phone number, which nobody checks in the web shop.')}</p>}
          </Part>
        )}
        <Part word={t('If')}>
          {conditions.length === 0 && <p className="muted">{t('Every sale at that place and time.')}</p>}
          {conditions.map((condition, i) => (
            <fieldset className="rule-condition" key={ids[i]} aria-label={t('Condition {i}', { i: i + 1 })}>
              <Goods label={t('Condition {i}: goods', { i: i + 1 })} everything={t('All goods')} catalog={catalog} value={condition} onChange={({ kind, product }) => setCondition(i, clean({ ...condition, kind, product } as unknown as RuleValue) as unknown as RuleCondition)} />
              <select aria-label={t('Condition {i}: what', { i: i + 1 })} value={condition.what} onChange={(e) => setCondition(i, { ...condition, what: e.target.value as RuleCondition['what'] })}>
                {Object.entries(facts).map(([key, text]) => (
                  <option key={key} value={key}>
                    {text}
                  </option>
                ))}
              </select>
              <span>{t('at least')}</span>
              <NumberInput label={t('Condition {i}: at least', { i: i + 1 })} value={condition.atLeast} onChange={(atLeast) => setCondition(i, { ...condition, atLeast })} />
              <span>{t('at most')}</span>
              <NumberInput label={t('Condition {i}: at most', { i: i + 1 })} value={condition.atMost} onChange={(atMost) => setCondition(i, { ...condition, atMost })} />
              {condition.what === 'amount' && <span>{currency}</span>}
              <button type="button" className="plain" onClick={() => setCondition(i)} aria-label={t('Remove condition {i}', { i: i + 1 })}>
                {t('Remove')}
              </button>
            </fieldset>
          ))}
          {conditions.length < 5 && (
            <button
              type="button"
              className="secondary"
              onClick={() => {
                setIds((all) => [...all, crypto.randomUUID()])
                change({ if: [...conditions, { what: 'pieces', atLeast: 1 }] })
              }}
            >
              {conditions.length === 0 ? t('Add a condition') : t('And also…')}
            </button>
          )}
        </Part>
        <Part word={t('Then')}>
          <div className="rule-condition">
            <select aria-label={t('What happens')} value={then.do} onChange={(e) => change({ alone: false, ...(['refuse', 'confirm', 'remind'].includes(e.target.value) && { code: undefined, uses: undefined, usesPerCustomer: undefined }), ...(e.target.value === 'freeDelivery' && { where: 'web' as const }), then: firstEffect(e.target.value as RuleEffect['do'], { kind: then.kind, product: then.product }) })}>
              {Object.entries(effects).map(([key, text]) => (
                <option key={key} value={key}>
                  {text}
                </option>
              ))}
            </select>
            {then.do === 'percent' && (
              <>
                <NumberInput label={t('Percentage')} value={then.percent} max={100} onChange={(percent) => change({ then: { ...then, percent } })} />
                <span>%</span>
              </>
            )}
            {then.do === 'amount' && (
              <>
                <NumberInput label={t('Amount')} value={then.amount} onChange={(amount) => change({ then: { ...then, amount } })} />
                <span>{currency}</span>
              </>
            )}
            {then.do === 'cheapestFree' && (
              <>
                <span>{t('of every')}</span>
                <NumberInput label={t('Pieces')} value={then.every} min={2} max={1000} step={1} onChange={(every) => change({ then: { ...then, every } })} />
                <span>{t('pieces')}</span>
              </>
            )}
            {isDiscount && (
              <>
                <span>{t('of')}</span>
                <Goods label={t('Goods that get cheaper')} everything={t('All goods')} catalog={catalog} value={then} onChange={({ kind, product }) => change({ then: clean({ ...then, kind, product } as unknown as RuleValue) as unknown as RuleEffect })} />
              </>
            )}
          </div>
          {(then.do === 'refuse' || then.do === 'confirm' || then.do === 'remind') && (
            <Field label={t('What people read')}>
              <input value={then.text ?? ''} maxLength={200} required onChange={(e) => change({ then: { ...then, text: e.target.value } })} />
            </Field>
          )}
          {isDiscount && (
            <label className="check">
              <input type="checkbox" checked={rule.alone ?? false} onChange={(e) => change({ alone: e.target.checked })} />
              {t('Not together with other rules. The customer gets whatever is better.')}
            </label>
          )}
        </Part>
      </div>
      <aside className="card rule-trial" aria-label={t('Try it')}>
        <h2>{t('In words')}</h2>
        {problems.length > 0 ? (
          <ul className="error">
            {problems.map(([field, message]) => (
              <li key={field}>{say(message)}</li>
            ))}
          </ul>
        ) : (
          <p>{say(trial?.sentence) ?? '…'}</p>
        )}
        {trial?.sentence && (
          <>
            <h2>{t('On your last orders')}</h2>
            {trial.orders === 0 ? (
              <p className="muted">{t('There are no orders yet to try it on.')}</p>
            ) : (
              <p>
                {t('Together with your other rules, it does something in {strong} of the last {orders} orders{discount}.', { strong: <strong>{trial.hits}</strong>, orders: trial.orders, discount: trial.discount && trial.discount !== '0' && <>{t(', and makes them {discount} cheaper', { discount: formatMoney(trial.discount, currency) })}</> })}
              </p>
            )}
            {trial.examples.length > 0 && (
              <ul className="rule-examples">
                {trial.examples.map((example) => (
                  <li key={example.orderId}>
                    <a href={`#/orders/${example.orderId}`} target="_blank" rel="noreferrer">
                      {example.number}
                    </a>
                    <small className="muted">{formatTime(example.at)}</small>
                    <span>{example.discount === '0' ? formatMoney(example.total, currency) : `−${formatMoney(example.discount, currency)}`}</span>
                  </li>
                ))}
              </ul>
            )}
            {rule.code && <p className="muted">{t('As if every customer had the code. In fact, fewer do.')}</p>}
            <p className="muted">{t('Only a trial: old orders never change.')}</p>
          </>
        )}
        <div className="tools">
          <button disabled={busy || !trial?.sentence || !rule.name.trim()}>{t('Save as draft')}</button>
          <button type="button" className="secondary" onClick={onCancel}>
            {t('Back')}
          </button>
        </div>
        <ErrorBox error={error} />
      </aside>
    </form>
  )
}
