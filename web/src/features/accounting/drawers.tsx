import type { ReactNode } from 'react'
import type { Decimal } from '../../shared/api/types'
import { useLoad } from '../../shared/hooks/use-load'
import { formatMoney, shopCurrency } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

interface OpenDrawer {
  id: string
  locationId: string
  register: string
  /** What it should hold now. */
  expected: Decimal
}

/** The open drawers. Load them again after an entry, because they hold another amount then. */
export const useDrawers = () => useLoad<OpenDrawer[]>('/money/drawers')

/** Which drawer the cash comes from or goes to. The entry appears there, too, so nobody has to write it twice. */
export function DrawerSelect({ drawers, value, onChange, error, other }: { drawers: ReturnType<typeof useDrawers>; value: string; onChange: (id: string) => void; error?: string; other?: ReactNode }) {
  const locations = useLoad<{ id: string; name: string }[]>('/locations').data
  if (!drawers.data) return <ErrorBox error={drawers.error} />
  if (drawers.data.length === 0 && !other) return <p className="warning">{t('No cash register is open. Open a cash shift first, so the drawer holds the right amount.')}</p>
  return (
    <Field label={t('Cash register')} error={error}>
      <select value={value} onChange={(e) => onChange(e.target.value)} required={!other}>
        {other ?? <option value="">{t('Choose…')}</option>}
        {drawers.data.map((d) => (
          <option key={d.id} value={d.id}>
            {[d.register, locations?.find((l) => l.id === d.locationId)?.name, formatMoney(d.expected, shopCurrency())].filter(Boolean).join(', ')}
          </option>
        ))}
      </select>
    </Field>
  )
}
