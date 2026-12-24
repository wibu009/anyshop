import { useEffect, useState } from 'react'
import { OutcomeNotice } from '../../account/outcome-notice'
import type { ChangeOutcome } from '../../account/types'
import { useSensitiveAction } from '../../account/use-sensitive-action'
import { useUser } from '../../account/user-context'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatTime } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

interface Gateway {
  key: string
  name: string
  description: string
  takesCurrency: boolean
  fields: { key: string; name: string; description: string; maxLength: number; isSecret: boolean }[]
  environments: string[]
  /** What to enter in the portal of the gateway. */
  notifyUrl: string
  setup: { environment: string; values: Record<string, string>; createdAt: string; testedAt: string | null; isEnabled: boolean } | null
}

const environments: Record<string, string> = {
  Practice: t('Practice, on this computer only'),
  Sandbox: t('Test system of the gateway, without real money'),
  Live: t('Real payments'),
}

function KeysForm({ gateway, busy, error, onSave }: { gateway: Gateway; busy: boolean; error: unknown; onSave: (body: object) => void }) {
  const [environment, setEnvironment] = useState(gateway.setup?.environment ?? gateway.environments[0] ?? '')
  const [values, setValues] = useState<Record<string, string>>(gateway.setup?.values ?? {})
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        onSave({ environment, values })
      }}
    >
      <Field label={t('Where it runs')} error={fieldError(error, 'environment')}>
        <select value={environment} onChange={(e) => setEnvironment(e.target.value)}>
          {gateway.environments.map((name) => (
            <option key={name} value={name}>
              {environments[name] ?? name}
            </option>
          ))}
        </select>
      </Field>
      {gateway.fields.map((field) => (
        <Field key={field.key} label={say(field.name)} error={fieldError(error, `values.${field.key}`)}>
          <input
            type={field.isSecret ? 'password' : 'text'}
            autoComplete="off"
            value={values[field.key] ?? ''}
            onChange={(e) => setValues((all) => ({ ...all, [field.key]: e.target.value }))}
            maxLength={field.maxLength}
            required
          />
          <small className="muted">
            {say(field.description)} {field.isSecret && t('It is encrypted, and nobody can read it here again.')}
          </small>
        </Field>
      ))}
      <button disabled={busy}>{gateway.setup ? t('Replace the keys') : t('Save the keys')}</button>
      <ErrorBox error={error} />
    </form>
  )
}

function GatewaySection({ gateway, onChanged }: { gateway: Gateway; onChanged: () => Promise<void> }) {
  const user = useUser()
  const { setup } = gateway
  const sensitive = useSensitiveAction()
  const { busy, error, run } = useAction()
  const [outcome, setOutcome] = useState<ChangeOutcome>()
  const [problem, setProblem] = useState<string>()
  // A new form after saving, so the secret does not stay on the page.
  const [saved, setSaved] = useState(0)
  const path = `/payment-gateways/${gateway.key}`
  const isUntested = setup !== null && setup.testedAt === null

  // Back from the test payment. The message of the gateway may not have arrived, for example on a developer's computer.
  useEffect(() => {
    if (!isUntested) return
    api.post<{ isPassed: boolean; problem: string | null }>(`${path}/check-test`).then(
      (result) => {
        setProblem(result.problem ?? undefined)
        if (result.isPassed) void onChanged()
      },
      () => undefined,
    )
  }, [isUntested, path, onChanged])

  const save = (body: object) =>
    void sensitive.run(async () => {
      setOutcome(await api.put<ChangeOutcome>(path, body))
      setSaved((n) => n + 1)
      await onChanged()
    })
  return (
    <section>
      <h2>{gateway.name}</h2>
      <p>{say(gateway.description)}</p>
      {!gateway.takesCurrency && <p className="warning">{t('{name} does not take the currency of this shop.', { name: gateway.name })}</p>}
      <OutcomeNotice outcome={outcome} />
      {setup && (
        <div className="card">
          <p>
            <span className="state" data-tone={setup.isEnabled ? 'good' : 'wait'}>
              {setup.isEnabled ? t('Customers can pay with it') : t('Off')}
            </span>
          </p>
          <dl>
            <dt>{t('Runs in')}</dt>
            <dd>{environments[setup.environment] ?? setup.environment}</dd>
            {gateway.fields.map((field) => (
              <div key={field.key} style={{ display: 'contents' }}>
                <dt>{say(field.name)}</dt>
                <dd>{field.isSecret ? t('Saved') : setup.values[field.key]}</dd>
              </div>
            ))}
            <dt>{t('Since')}</dt>
            <dd>{formatTime(setup.createdAt)}</dd>
            <dt>{t('Test payment')}</dt>
            <dd>{setup.testedAt ? t('Worked, {testedAt}', { testedAt: formatTime(setup.testedAt) }) : t('Not yet')}</dd>
            <dt>{t('Address for its messages')}</dt>
            <dd>
              <code>{gateway.notifyUrl}</code>
            </dd>
          </dl>
          <p className="muted">{t('Enter this address in the portal of {name} (“IPN URL”). Without it, the shop hears about a payment a few minutes later.', { name: gateway.name })}</p>
          {problem && <p className="warning">{t('The test payment did not work: {problem}', { problem })}</p>}
          <button
            type="button"
            className={setup.testedAt ? 'secondary' : ''}
            disabled={busy}
            onClick={() => void run(async () => window.location.assign(await api.post<string>(`${path}/test`)))}
          >
            {t('Make a test payment')}
          </button>{' '}
          {setup.testedAt && !setup.isEnabled && (
            <button type="button" disabled={sensitive.busy} onClick={() => void sensitive.run(async () => (await api.post<void>(`${path}/enable`), await onChanged()))}>
              {t('Let customers pay with it')}
            </button>
          )}{' '}
          {setup.isEnabled && (
            <button type="button" className="secondary" disabled={busy} onClick={() => void run(async () => (await api.post<void>(`${path}/disable`), await onChanged()))}>
              {t('Turn off')}
            </button>
          )}{' '}
          <button
            type="button"
            className="plain"
            disabled={sensitive.busy}
            onClick={() => confirm(t('Remove the keys? Refunds of earlier payments then only work in the portal of the gateway.')) && save({})}
          >
            {t('Remove the keys')}
          </button>
          {setup.environment === 'Live' && <p className="muted">{t('A test payment moves 10,000 of real money to your account at {name}.', { name: gateway.name })}</p>}
          <ErrorBox error={error} />
        </div>
      )}
      <h3>{setup ? t('Other keys') : t('Your keys')}</h3>
      <KeysForm key={`${setup?.createdAt} ${saved}`} gateway={gateway} busy={sensitive.busy || !user.hasPasskey || !gateway.takesCurrency} error={sensitive.error} onSave={save} />
      {sensitive.dialog}
    </section>
  )
}

export function GatewaysPage() {
  const user = useUser()
  const { data, error, reload } = useLoad<{ canKeepSecrets: boolean; gateways: Gateway[] }>('/payment-gateways')
  return (
    <>
      <h1>{t('Payment gateways')}</h1>
      <p className="muted">
        {t('Customers pay with a card or an app before you send anything. New keys need your passkey, and once the shop has made its first sale, they wait 24 hours. A test payment has to work before customers can use them. Turning a gateway off works at once.')}
      </p>
      {!user.hasPasskey && (
        <p className="warning">
          {t('You need a passkey for these settings. {link}.', { link: <a href="#/account">{t('Add one to your account')}</a> })}
        </p>
      )}
      {data && !data.canKeepSecrets && (
        <p className="warning">{t('The server has no key to keep secrets with. See “Payment gateways” in docs/OPERATIONS.md.')}</p>
      )}
      <ErrorBox error={error} />
      {data?.gateways.map((gateway) => (
        <GatewaySection key={gateway.key} gateway={gateway} onChanged={reload} />
      ))}
    </>
  )
}
