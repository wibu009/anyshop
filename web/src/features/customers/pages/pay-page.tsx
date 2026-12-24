import { useState } from 'react'
import type { CustomerMatch } from '../types'
import { LocationSelect } from '../../inventory/location-select'
import type { Location } from '../../inventory/types'
import { keepEnter } from '../../orders/scanner'
import { CounterPayment, takeText, useCounterPayment } from '../../payments/counter-payment'
import { ShiftSelect, useShift } from '../../payments/shift-select'
import { useLoad } from '../../../shared/hooks/use-load'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { isAmount, isLess } from '../../../shared/lib/amount'
import { currencyDecimals, formatMoney, shopCurrency } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'
import { t } from '../../../shared/i18n/t'

/** A customer pays for goods that they took earlier. */
export function PayPage({ id }: { id: string }) {
  const customer = useLoad<CustomerMatch>(`/customers/${id}/match`)
  const locations = useLoad<Location[]>('/locations')
  // The customer is a part of the name, so an unanswered payment never counts for somebody else.
  const request = useSafeSubmit<object, void>(`payment of customer ${id}`, `/customers/${id}/pay`)
  const [locationId, setLocationId] = useState('')
  const [typed, setTyped] = useState<string>()
  const [paid, setPaid] = useState('')
  const shift = useShift(locationId, request.error)
  const due = customer.data?.due ?? '0'
  const decimals = currencyDecimals()
  const amount = typed ?? (due === '0' ? '' : due)
  const isFine = isAmount(amount.trim(), decimals) && Number(amount) > 0 && !isLess(due, amount.trim(), decimals)
  const payment = useCounterPayment(isFine ? amount.trim() : undefined)
  const done = (sum: string) => {
    setPaid(sum)
    setTyped(undefined)
    payment.reset()
    void customer.reload()
  }
  if (!customer.data) return <ErrorBox error={customer.error} />
  return (
    <>
      <h1>{t('Money from {name}', { name: customer.data.name })}</h1>
      <p className="total">{due === '0' ? t('Everything is paid.') : t('Has to pay {due}', { due: formatMoney(due, shopCurrency()) })}</p>
      {request.unanswered && <UnansweredNotice what={t('payment')} onRetry={() => void request.retry(() => done(''))} onDiscard={request.discard} />}
      {paid && (
        <div className="success" role="status">
          {t('{amount} is recorded.', { amount: formatMoney(paid, shopCurrency()) })}
        </div>
      )}
      {due !== '0' && (
        <form
          className="card"
          onKeyDown={keepEnter}
          onSubmit={(e) => {
            e.preventDefault()
            if (!payment.isReady) return
            const sum = amount.trim()
            const { transfer } = payment.body
            void request.submit({ locationId, amount: sum, ...(shift.id && { cashShiftId: shift.id }), ...(transfer && { transfer }) }, () => done(sum))
          }}
        >
          <LocationSelect locations={locations.data} value={locationId} onChange={setLocationId} error={fieldError(request.error, 'locationId')} />
          {locationId && <ShiftSelect shift={shift} />}
          <Field label={t('Pays now')} error={amount.trim() && !isFine ? t('This has to be a part of what the customer owes.') : fieldError(request.error, 'amount')}>
            <MoneyInput value={amount} onChange={setTyped} required />
          </Field>
          <CounterPayment payment={payment} currency={shopCurrency()} error={request.error} />
          <button disabled={request.busy || request.unanswered || !payment.isReady || !locationId}>{takeText(payment, t('Take the cash'), t('The money arrived'), t('Everything is there'))}</button>
          <ErrorBox error={request.error} />
        </form>
      )}
    </>
  )
}
