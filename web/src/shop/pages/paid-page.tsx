import { useEffect, useState } from 'react'
import { knownOrders } from '../orders'
import { Link, navigate } from '../router'
import { useTitle } from '../use-title'
import { api } from '../../shared/api/client'
import { t } from '../../shared/i18n/t'

/**
 * Where the payment gateway sends the customer back to. What the address says proves nothing, so the shop asks the
 * gateway itself and then shows the order.
 */
export function PaidPage({ number }: { number: string }) {
  const [isLost, setIsLost] = useState(false)
  useTitle(t('Payment'))
  useEffect(() => {
    // The test payment of the owner.
    if (number === 'test') return window.location.replace('/admin/#/gateways')
    const order = knownOrders().find((o) => o.number === number)
    if (!order) return setIsLost(true)
    const show = () => navigate(`/order#${order.token}`, true)
    api.post<void>('/web-shop/orders/check-payment', { token: order.token }).then(show, show)
  }, [number])
  if (!isLost) return <div className="loading" aria-busy="true" />
  return (
    <div className="inner simple">
      <h1>{t('Thank you')}</h1>
      <p>{t('This browser does not know your order {number}. Open the link you got when you ordered, or look for it with your phone number.', { number })}</p>
      <Link className="button" href="/track">
        {t('Find my order')}
      </Link>
    </div>
  )
}
