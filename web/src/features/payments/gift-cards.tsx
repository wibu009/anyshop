import { useState } from 'react'
import type { CounterPaymentState } from './counter-payment'
import { api } from '../../shared/api/client'
import type { Decimal } from '../../shared/api/types'
import { useAction } from '../../shared/hooks/use-action'
import { formatMoney } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { t } from '../../shared/i18n/t'

export interface GiftCard {
  id: string
  lastFour: string
  balance: Decimal
  createdAt: string
}

/** The cards that a customer gives at the counter. Each pays as much as it can. */
export function GiftCardsField({ payment, currency }: { payment: CounterPaymentState; currency: string }) {
  const [code, setCode] = useState('')
  const [isOpen, setIsOpen] = useState(false)
  const { busy, error, run } = useAction()
  const add = () =>
    void run(async () => {
      const card = await api.post<GiftCard>('/gift-cards/find', { code })
      payment.addCard({ code, id: card.id, lastFour: card.lastFour, balance: card.balance })
      setCode('')
      setIsOpen(false)
    })
  return (
    <div className="gift-cards">
      {payment.cards.length > 0 && (
        <ul aria-label={t('Gift cards')}>
          {payment.cards.map((card) => (
            <li key={card.id}>
              <span>
                {t('Gift card …{lastFour}', { lastFour: card.lastFour })} <strong>{formatMoney(card.amount, currency)}</strong>{' '}
                <small className="muted">{Number(card.balance) === 0 ? t('empty') : t('of {balance}', { balance: formatMoney(card.balance, currency) })}</small>
              </span>
              <button type="button" className="plain" onClick={() => payment.removeCard(card.id)} aria-label={t('Remove the gift card …{lastFour}', { lastFour: card.lastFour })}>
                {t('Remove')}
              </button>
            </li>
          ))}
        </ul>
      )}
      {isOpen ? (
        <span className="table-other">
          <input
            autoFocus
            autoComplete="off"
            maxLength={40}
            aria-label={t('Code of the gift card')}
            placeholder={t('Scan or type the code')}
            value={code}
            onChange={(e) => setCode(e.target.value)}
            onKeyDown={(e) => {
              if (e.key !== 'Enter') return
              // A scanner ends with it, and that must not complete the sale.
              e.preventDefault()
              if (code.trim()) add()
            }}
          />
          <button type="button" className="secondary" disabled={busy || !code.trim()} onClick={add}>
            {t('Use it')}
          </button>
        </span>
      ) : (
        (payment.rest === undefined || Number(payment.rest) > 0) && (
          <button type="button" className="plain" onClick={() => setIsOpen(true)}>
            {t('Pay with a gift card')}
          </button>
        )
      )}
      <ErrorBox error={error} />
    </div>
  )
}
