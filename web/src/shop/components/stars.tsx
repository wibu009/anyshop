import { formatNumber } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'

/** What customers say, as stars and as words for whoever does not see them. */
export function Stars({ average, count }: { average: string | number; count?: number }) {
  const value = Number(average)
  return (
    <span className="stars">
      <span className="star-row" style={{ '--part': `${(value / 5) * 100}%` } as React.CSSProperties} aria-hidden="true">
        ★★★★★
      </span>
      <span className="hidden">{t('{average} of 5 stars', { average: formatNumber(String(average), 1) })}</span>
      {count !== undefined && <span className="muted"> ({formatNumber(String(count))})</span>}
    </span>
  )
}
