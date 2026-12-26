import { useMemo } from 'react'
import { renderSVG } from 'uqr'
import type { Repair } from './types'
import type { Setting } from '../configuration/types'
import type { Location } from '../inventory/types'
import { receiptWidth } from '../orders/receipt'
import { useLoad } from '../../shared/hooks/use-load'
import { formatDate, formatMoney, formatTime, shopCurrency, shopName } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'

/** What the customer takes home instead of the thing. The code opens the page that says how far it is. */
export function RepairSlip({ repair, link }: { repair: Repair; link: string }) {
  const settings = useLoad<Setting[]>('/configuration/settings')
  const locations = useLoad<Location[]>('/locations')
  const picture = useMemo(() => renderSVG(link, { border: 1 }), [link])
  const text = (key: string) => String(settings.data?.find((s) => s.key === key)?.value ?? '')
  const { summary } = repair
  const rows = [
    [t('Customer'), summary.customer],
    [t('Phone'), summary.phone],
    [t('What it is'), summary.item],
    [t('Serial number'), summary.serial],
    [t('What is wrong'), repair.fault],
    [t('Came with it'), repair.accessories],
    [t('Costs'), summary.isUnderWarranty ? t('Nothing, it is under warranty') : summary.estimate && t('About {amount}', { amount: formatMoney(summary.estimate, shopCurrency()) })],
    [t('Ready on'), summary.promisedOn && formatDate(summary.promisedOn)],
  ].filter((row): row is [string, string] => Boolean(row[1]))
  return (
    <article className="receipt repair-slip" style={{ width: receiptWidth(text('receipt-paper')) }} aria-label={t('Slip')}>
      <h2>{shopName()}</h2>
      <p className="lines">{[text('receipt-header'), locations.data?.find((l) => l.id === summary.locationId)?.address].filter(Boolean).join('\n')}</p>
      <p>
        <strong>{t('Repair {number}', { number: summary.number })}</strong>
        <br />
        {formatTime(summary.createdAt)}
      </p>
      <dl>
        {rows.map(([name, value]) => (
          <div key={name}>
            <dt>{name}</dt>
            <dd>{value}</dd>
          </div>
        ))}
      </dl>
      <img src={`data:image/svg+xml,${encodeURIComponent(picture)}`} alt={t('Code of the repair')} />
      <p>{t('Scan the code to see how far it is. Bring this slip when you pick it up.')}</p>
    </article>
  )
}
