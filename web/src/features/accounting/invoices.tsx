import { useState } from 'react'
import { can, useUser } from '../account/user-context'
import { api } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { useLoad } from '../../shared/hooks/use-load'
import { formatMoney, formatTime } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'
import { say } from '../../shared/i18n/say'

export interface Buyer {
  name: string | null
  company: string | null
  taxCode: string | null
  address: string | null
  email: string | null
}

export interface Invoice {
  id: string
  orderId: string
  orderNumber: string
  kind: 'Original' | 'Adjustment' | 'Replacement'
  status: 'Waiting' | 'Issued' | 'Refused' | 'Dropped'
  form: string | null
  number: string | null
  lookupCode: string | null
  taxOfficeCode: string | null
  refersToId: string | null
  buyer: Buyer
  net: string
  tax: string
  total: string
  problem: string | null
  /** It has the details of a person, and this account may not see them. */
  isBuyerHidden: boolean
  /** The one that counts now. */
  counts: boolean
  createdAt: string
  issuedAt: string | null
}

export const invoiceKinds = { Original: t('Invoice'), Adjustment: t('Takes returned goods off'), Replacement: t('Replaces another invoice') }
export const invoiceStates = { Waiting: t('Waits for the provider'), Issued: t('Issued'), Refused: t('Refused'), Dropped: t('Given up') }
const tones = { Waiting: 'wait', Issued: 'good', Refused: 'bad', Dropped: undefined }

const isReplaced = (invoice: Invoice) => invoice.status === 'Issued' && invoice.kind !== 'Adjustment' && !invoice.counts

export function InvoiceState({ invoice }: { invoice: Invoice }) {
  return (
    <span className="state" data-tone={isReplaced(invoice) ? undefined : tones[invoice.status]}>
      {isReplaced(invoice) ? t('Replaced') : invoiceStates[invoice.status]}
    </span>
  )
}

export const buyerText = (buyer: Buyer) => [buyer.company ?? buyer.name, buyer.taxCode].filter(Boolean).join(', ') || t('A customer who wants none')

export function InvoiceLink({ invoice }: { invoice: Invoice }) {
  return invoice.number ? <a href={`/api/invoices/${invoice.id}/file`}>{invoice.number}</a> : <>—</>
}

function BuyerForm({ first, label, hint, onSend }: { first?: Buyer; label: string; hint?: string; onSend: (buyer: Record<string, string>) => Promise<void> }) {
  const [values, setValues] = useState({ company: first?.company ?? '', taxCode: first?.taxCode ?? '', address: first?.address ?? '', name: first?.name ?? '', email: first?.email ?? '' })
  const { busy, error, run } = useAction()
  const input = (key: keyof typeof values, maxLength: number) => ({ value: values[key], maxLength, onChange: (e: { target: { value: string } }) => setValues({ ...values, [key]: e.target.value }) })
  return (
    <form
      onSubmit={(e) => {
        e.preventDefault()
        void run(() => onSend(Object.fromEntries(Object.entries(values).filter(([, value]) => value.trim()))))
      }}
    >
      <Field label={t('Company (optional)')} error={fieldError(error, 'company')}>
        <input {...input('company', 400)} />
      </Field>
      <Field label={t('Tax code')} error={fieldError(error, 'taxCode')}>
        <input {...input('taxCode', 20)} />
      </Field>
      <Field label={t('Address on the invoice')} error={fieldError(error, 'address')}>
        <input {...input('address', 400)} />
      </Field>
      <Field label={t('Name of the buyer (optional)')} error={fieldError(error, 'name')}>
        <input {...input('name', 200)} />
      </Field>
      <Field label={t('Email for the invoice (optional)')} error={fieldError(error, 'email')}>
        <input type="email" {...input('email', 200)} />
      </Field>
      <p className="muted">{hint ?? t('Leave everything empty for a customer who wants no invoice.')}</p>
      <button disabled={busy}>{label}</button>
      <ErrorBox error={error} />
    </form>
  )
}

/** What somebody can do about an invoice of an order. */
function InvoiceWork({ invoice, isFinal, onChanged }: { invoice: Invoice; isFinal: boolean; onChanged: () => Promise<void> }) {
  const [id, setId] = useState(() => crypto.randomUUID())
  const { busy, error, run } = useAction()
  const user = useUser()
  const keepsBooks = can(user, 'KeepBooks')
  const path = `/orders/${invoice.orderId}/invoices/${invoice.id}`
  if (invoice.status === 'Refused' && !can(user, ...(invoice.kind === 'Replacement' ? (['KeepBooks'] as const) : (['Sell', 'KeepBooks'] as const)))) return null
  if (invoice.status === 'Refused')
    return (
      <>
        {invoice.kind !== 'Adjustment' && (
          <BuyerForm
            first={invoice.buyer}
            hint={invoice.isBuyerHidden ? t('Your role may not see the details of a person here, so enter them again.') : undefined}
            label={t('Try again with these details')}
            onSend={async (buyer) => {
              await api.post<void>(`${path}/again`, { buyer })
              await onChanged()
            }}
          />
        )}
        {invoice.kind === 'Adjustment' && (
          <button disabled={busy} onClick={() => void run(async () => (await api.post<void>(`${path}/again`, {}), await onChanged()))}>
            {t('Try again')}
          </button>
        )}
        {keepsBooks && (
          <button className="secondary" disabled={busy} onClick={() => confirm(t('Give this invoice up? AnyShop does not try it again. Do this if you wrote it in the portal of the provider.')) && void run(async () => (await api.post<void>(`${path}/give-up`), await onChanged()))}>
            {t('Give it up')}
          </button>
        )}
        <ErrorBox error={error} />
      </>
    )
  if (!invoice.counts || !keepsBooks || isFinal) return null
  return (
    <details>
      <summary>{t('The buyer is wrong')}</summary>
      <p className="muted">{t('An issued invoice never changes. Another one replaces it, and names it.')}</p>
      <BuyerForm
        first={invoice.buyer}
        label={t('Replace the invoice')}
        onSend={async (buyer) => {
          await api.post<void>(`${path}/replace`, { id, buyer })
          setId(crypto.randomUUID())
          await onChanged()
        }}
      />
    </details>
  )
}

/** The electronic invoices of an order. Nothing while the shop has no provider. */
export function OrderInvoices({ orderId, hasGoods }: { orderId: string; hasGoods: boolean }) {
  const { data, error, reload } = useLoad<{ isConnected: boolean; invoices: Invoice[] }>(`/orders/${orderId}/invoices`)
  const user = useUser()
  if (!data || (!data.isConnected && data.invoices.length === 0)) return <ErrorBox error={error} />
  const isOpen = data.invoices.every((i) => i.status === 'Dropped')
  const isGivenUp = isOpen && data.invoices.length > 0
  return (
    <section aria-label={t('Electronic invoice')}>
      <h2>{t('Electronic invoice')}</h2>
      <ErrorBox error={error} />
      {data.invoices.map((invoice) => (
        <div key={invoice.id} className="card">
          <p>
            <strong>{invoiceKinds[invoice.kind]}</strong> <InvoiceState invoice={invoice} />
          </p>
          <p>
            {invoice.number && (
              <>
                {t('Number {number} of {time}', { number: <InvoiceLink invoice={invoice} />, time: formatTime(invoice.issuedAt!) })}
                <br />
              </>
            )}
            {invoice.isBuyerHidden && !invoice.buyer.company ? t('A person') : buyerText(invoice.buyer)}, {invoice.kind === 'Adjustment' && '−'}
            {formatMoney(invoice.total)}
          </p>
          {invoice.lookupCode && <p className="muted">{t('Code to find it at the provider: {code}', { code: <code>{invoice.lookupCode}</code> })}</p>}
          {invoice.problem && invoice.status !== 'Dropped' && <p className={invoice.status === 'Refused' ? 'error' : 'warning'}>{say(invoice.problem)}</p>}
          <InvoiceWork key={invoice.status} invoice={invoice} isFinal={data.invoices.some((i) => i.kind === 'Adjustment' || (i.refersToId === invoice.id && i.status !== 'Dropped'))} onChanged={reload} />
        </div>
      ))}
      {data.invoices.some((i) => i.status === 'Waiting') && (
        <button className="secondary" onClick={() => void reload()}>
          {t('Look again')}
        </button>
      )}
      {isOpen && data.isConnected && !hasGoods && <p className="muted">{t('The invoice is written when the customer has the goods.')}</p>}
      {isOpen && data.isConnected && hasGoods && (isGivenUp ? can(user, 'KeepBooks') : can(user, 'Sell', 'KeepBooks')) && (
        <BuyerForm
          hint={isGivenUp ? t('Somebody gave an invoice of this order up. Look in the portal of the provider first, or the customer gets two.') : undefined}
          label={t('Write the invoice')}
          onSend={async (buyer) => {
            await api.post<void>(`/orders/${orderId}/invoices`, { buyer })
            await reload()
          }}
        />
      )}
    </section>
  )
}
