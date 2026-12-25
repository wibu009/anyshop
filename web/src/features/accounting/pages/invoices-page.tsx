import { useState } from 'react'
import { useSensitiveAction } from '../../account/use-sensitive-action'
import { useUser } from '../../account/user-context'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatTime } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'
import { InvoiceLink, InvoiceState, buyerText, invoiceKinds, invoiceStates, type Invoice } from '../invoices'

interface Form {
  form: string
  series: string
}

interface Account {
  canKeepSecrets: boolean
  environments: (keyof typeof systems)[]
  providers: { key: string; name: string; help: string }[]
  account: { id: string; provider: string; name: string; environment: keyof typeof systems; userName: string; form: string; series: string; canRead: boolean; problem: string | null } | null
}

const systems = { Practice: t('Practice, on this computer'), Live: t('Real, and the tax office gets the invoices') }
const formText = (form: Form) => `${form.series} (${form.form.startsWith('2') ? t('sales invoice without tax rates') : t('invoice with value added tax')})`

/** Connects an account, or gives the connected one another password or series. */
function ConnectForm({ data, onDone }: { data: Account; onDone: () => Promise<void> }) {
  const old = data.account
  const [id] = useState(() => crypto.randomUUID())
  const [provider, setProvider] = useState(old?.provider ?? data.providers[0]!.key)
  const [environment, setEnvironment] = useState(old?.environment ?? (data.environments.includes('Live') ? 'Live' : data.environments[0]!))
  const [userName, setUserName] = useState(old?.userName ?? '')
  const [password, setPassword] = useState('')
  const [forms, setForms] = useState<Form[]>()
  const [chosen, setChosen] = useState(0)
  const { busy, error, run, dialog } = useSensitiveAction()
  const change = (set: (value: string) => void) => (e: { target: { value: string } }) => (set(e.target.value), setForms(undefined))
  return (
    <>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            const account = { provider, environment, userName, password }
            if (forms) {
              await api.post<void>('/invoices/account', { id, ...account, ...forms[chosen] })
              setPassword('')
              setForms(undefined)
              return onDone()
            }
            const found = await api.post<Form[]>('/invoices/account/forms', account)
            setForms(found)
            setChosen(Math.max(0, found.findIndex((f) => f.form === old?.form && f.series === old.series)))
          })
        }}
      >
        <p className="muted">{say(data.providers.find((p) => p.key === provider)?.help ?? '')}</p>
        {!old && (
          <>
            <Field label={t('Provider')}>
              <select value={provider} onChange={change(setProvider)}>
                {data.providers.map((p) => (
                  <option key={p.key} value={p.key}>
                    {p.name}
                  </option>
                ))}
              </select>
            </Field>
            <Field label={t('Which system')} error={fieldError(error, 'environment')}>
              <select value={environment} onChange={change((value) => setEnvironment(value as typeof environment))}>
                {data.environments.map((e) => (
                  <option key={e} value={e}>
                    {systems[e]}
                  </option>
                ))}
              </select>
            </Field>
            <Field label={t('User name at the provider')} error={fieldError(error, 'userName')}>
              <input autoComplete="off" value={userName} onChange={change(setUserName)} required maxLength={50} />
            </Field>
          </>
        )}
        <Field label={t('Password at the provider')} error={fieldError(error, 'password')}>
          <input type="password" autoComplete="off" value={password} onChange={change(setPassword)} required maxLength={200} />
        </Field>
        {forms && (
          <Field label={t('Series for new invoices')} error={fieldError(error, 'series')}>
            <select value={chosen} onChange={(e) => setChosen(Number(e.target.value))}>
              {forms.map((f, i) => (
                <option key={`${f.form} ${f.series}`} value={i}>
                  {formText(f)}
                </option>
              ))}
            </select>
          </Field>
        )}
        <button disabled={busy}>{!forms ? t('Check the password') : old ? t('Save the account') : t('Connect the provider')}</button>
        <ErrorBox error={error} />
      </form>
      {dialog}
    </>
  )
}

function AccountCard({ data, onChanged }: { data: Account; onChanged: () => Promise<void> }) {
  const isOwner = useUser().isOwner
  const { busy, error, run, dialog } = useSensitiveAction()
  const { account } = data
  if (!data.canKeepSecrets) return <p className="warning">{t('The server has no key for secrets yet, so it cannot keep the password of the provider. docs/OPERATIONS.md says how to set it.')}</p>
  if (!account)
    return data.providers.length === 0 ? (
      <p className="muted">{t('The providers that AnyShop knows only work in Vietnam, and this shop has another currency.')}</p>
    ) : isOwner ? (
      <section className="card">
        <h2>{t('Connect a provider')}</h2>
        <ConnectForm data={data} onDone={onChanged} />
      </section>
    ) : (
      <p className="muted">{t('No provider is connected. Only the owner can do that.')}</p>
    )
  return (
    <section className="card wide">
      <h2>{account.name}</h2>
      <p>
        <span className="state" data-tone={account.environment === 'Live' ? 'good' : 'wait'}>
          {systems[account.environment]}
        </span>{' '}
        {account.userName}, {formText(account)}
      </p>
      {!account.canRead && <p className="warning">{t('The key of the server changed, so it cannot read the password any more. Enter it again.')}</p>}
      {account.problem && <p className="error">{t('The provider does not accept the password: {problem}', { problem: say(account.problem) })}</p>}
      <p className="muted">{t('Whether every sale gets an invoice by itself is in the {link}.', { link: <a href="#/settings">{t('Shop settings')}</a> })}</p>
      {isOwner && (
        <>
          <details open={!account.canRead || account.problem !== null}>
            <summary>{t('Another password or series')}</summary>
            <ConnectForm data={data} onDone={onChanged} />
          </details>
          <button
            className="secondary"
            disabled={busy}
            onClick={() => confirm(t('Disconnect the provider? New sales get no invoice, and the ones that wait are not sent.')) && void run(async () => (await api.post<void>('/invoices/account/remove'), await onChanged()))}
          >
            {t('Disconnect')}
          </button>
          <ErrorBox error={error} />
          {dialog}
        </>
      )}
    </section>
  )
}

interface List {
  toRepair: number
  hasMore: boolean
  invoices: Invoice[]
}

function InvoiceList() {
  const [status, setStatus] = useState('')
  const { data, error } = useLoad<List>(`/invoices${status && `?status=${status}`}`)
  const [more, setMore] = useState<{ of: List; list: List }>()
  const loading = useAction()
  const older = more && more.of === data ? more.list : undefined
  const invoices = [...(data?.invoices ?? []), ...(older?.invoices ?? [])]
  return (
    <>
      <h2>{t('All invoices')}</h2>
      <ErrorBox error={error ?? loading.error} />
      {data && data.toRepair > 0 && <p className="error">{t('{count} invoices need somebody who looks at them. The reason is on the page of the order.', { count: data.toRepair })}</p>}
      <Field label={t('Show')}>
        <select value={status} onChange={(e) => setStatus(e.target.value)}>
          <option value="">{t('Everything')}</option>
          {Object.entries(invoiceStates).map(([key, name]) => (
            <option key={key} value={key}>
              {name}
            </option>
          ))}
        </select>
      </Field>
      {data && invoices.length === 0 && <p className="muted">{t('No invoices yet.')}</p>}
      {invoices.length > 0 && (
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>{t('Time')}</th>
                <th>{t('Order')}</th>
                <th>{t('Number')}</th>
                <th>{t('Kind')}</th>
                <th>{t('Buyer')}</th>
                <th className="number">{t('Total')}</th>
                <th>{t('Status')}</th>
              </tr>
            </thead>
            <tbody>
              {invoices.map((i) => (
                <tr key={i.id}>
                  <td>{formatTime(i.issuedAt ?? i.createdAt)}</td>
                  <td>
                    <a href={`#/orders/${i.orderId}`}>{i.orderNumber}</a>
                  </td>
                  <td>
                    <InvoiceLink invoice={i} />
                  </td>
                  <td>{invoiceKinds[i.kind]}</td>
                  <td>{buyerText(i.buyer)}</td>
                  <td className="number">
                    {i.kind === 'Adjustment' && '−'}
                    {formatMoney(i.total)}
                  </td>
                  <td>
                    <InvoiceState invoice={i} />
                    {i.problem && <div className="muted">{say(i.problem)}</div>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && (older ?? data).hasMore && (
        <button
          className="secondary"
          disabled={loading.busy}
          onClick={() =>
            void loading.run(async () => {
              const next = await api.get<List>(`/invoices?${status && `status=${status}&`}before=${invoices.at(-1)!.id}`)
              setMore({ of: data, list: { ...next, invoices: [...(older?.invoices ?? []), ...next.invoices] } })
            })
          }
        >
          {t('Show more')}
        </button>
      )}
    </>
  )
}

/** The electronic invoices of the shop, and the company that issues them. */
export function InvoicesPage() {
  const { data, error, reload } = useLoad<Account>('/invoices/account')
  return (
    <>
      <h1>{t('Invoices')}</h1>
      <p className="muted">{t('A provider signs the invoices and sends them to the tax office. AnyShop tells it what was sold, takes returned goods off with another invoice, and never changes one that is issued. Your accountant should check the first ones.')}</p>
      <ErrorBox error={error} />
      {data && <AccountCard key={data.account?.id} data={data} onChanged={reload} />}
      <InvoiceList />
    </>
  )
}
