import { useState } from 'react'
import { KnownOrders } from './order-page'
import { newToken } from '../orders'
import { navigate } from '../router'
import { useTitle } from '../use-title'
import { api } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

export function TrackPage() {
  const { busy, error, run } = useAction()
  const [number, setNumber] = useState('')
  const [phone, setPhone] = useState('')
  useTitle(t('Where is my order?'))
  return (
    <div className="inner simple">
      <h1>{t('Where is my order?')}</h1>
      <form
        className="panel"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => {
            const trackingToken = newToken()
            await api.post<void>('/web-shop/orders/find', { number: number.trim(), phone, trackingToken })
            navigate(`/order#${trackingToken}`)
          })
        }}
      >
        <Field label={t('Order number, such as W-000123')} error={fieldError(error, 'number')}>
          <input value={number} onChange={(e) => setNumber(e.target.value)} required maxLength={20} />
        </Field>
        <Field label={t('Phone number that you ordered with')} error={fieldError(error, 'phone')}>
          <input type="tel" value={phone} onChange={(e) => setPhone(e.target.value)} required maxLength={20} autoComplete="tel" />
        </Field>
        <button className="button" disabled={busy}>
          {t('Find it')}
        </button>
        <ErrorBox error={error} />
      </form>
      <KnownOrders />
    </div>
  )
}
