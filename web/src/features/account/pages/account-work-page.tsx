import { useState } from 'react'
import { AuditEntries } from '../audit-entries'
import { deviceName } from '../device-name'
import type { AccountWork } from '../types'
import { useUser } from '../user-context'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatMoney, formatNumber, formatTime, shopCurrency } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'

const figureNames: Record<string, string> = {
  Sales: t('Sales'),
  'Discounts by hand': t('Discounts by hand'),
  'Points of customers used': t('Points of customers used'),
  'Points given to customers': t('Points given to customers'),
  'Taken off tabs': t('Taken off tabs'),
  'Money paid back': t('Money paid back'),
  'Cash taken out of a drawer': t('Cash taken out of a drawer'),
}

const periods: [days: number, name: string][] = [[1, t('Last 24 hours')], [7, t('Last 7 days')], [30, t('Last 30 days')], [180, t('Last 180 days')]]

/** What one account did. The first page to open when somebody else may have used it. */
export function AccountWorkPage({ id }: { id: string }) {
  const user = useUser()
  const [days, setDays] = useState(7)
  const { data: work, error } = useLoad<AccountWork>(`/accounts/${id}/work?days=${days}`)
  return (
    <>
      <p>
        <a href="#/staff">{t('← Staff')}</a>
      </p>
      <h1>{work ? t('What {name} did', { name: work.name }) : t('Loading…')}</h1>
      <ErrorBox error={error} />
      {work && (
        <>
          <p className="muted">
            {work.email}{work.isDisabled && t(', closed')}.{' '}
            {id === user.id
              ? t('Choose a new password on the page {link}, and remove passkeys and apps that are not yours.', { link: <a href="#/account">{t('My account')}</a> })
              : t('If somebody else used this account, reset its sign-in on the page {link}.', { link: <a href="#/staff">{t('Staff')}</a> })}
          </p>
          <p className="choices" role="group" aria-label={t('Time')}>
            {periods.map(([d, name]) => (
              <button key={d} type="button" className={d === days ? undefined : 'secondary'} aria-pressed={d === days} onClick={() => setDays(d)}>
                {name}
              </button>
            ))}
          </p>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>{t('What')}</th>
                  <th className="number">{t('How often')}</th>
                  <th className="number">{t('Together')}</th>
                </tr>
              </thead>
              <tbody>
                {work.figures.map((f) => (
                  <tr key={f.name}>
                    <td>{figureNames[f.name] ?? f.name}</td>
                    <td className="number">{formatNumber(String(f.count))}</td>
                    <td className="number">{f.amount !== null && formatMoney(f.amount, shopCurrency())}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <h2>{t('Devices')}</h2>
          {work.sessions.length === 0 ? (
            <p>{t('Nobody signed in with this account in this time.')}</p>
          ) : (
            <div className="table">
              <table>
                <thead>
                  <tr>
                    <th>{t('Device')}</th>
                    <th>{t('Network address')}</th>
                    <th>{t('Signed in')}</th>
                    <th>{t('Last used')}</th>
                    <th>{t('State')}</th>
                  </tr>
                </thead>
                <tbody>
                  {work.sessions.map((s) => (
                    <tr key={s.id}>
                      <td>{deviceName(s.device)}</td>
                      <td>{s.address}</td>
                      <td>{formatTime(s.createdAt)}</td>
                      <td>{formatTime(s.lastUsedAt)}</td>
                      <td>{s.isOpen ? t('Signed in now') : t('Ended')}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </>
      )}

      <h2>{t('In the audit log')}</h2>
      <AuditEntries account={id} />
    </>
  )
}
