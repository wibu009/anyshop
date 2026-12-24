import { useState } from 'react'
import type { CashShift, CashShiftSummary } from '../types'
import { LocationSelect } from '../../inventory/location-select'
import type { Location } from '../../inventory/types'
import { useLoad } from '../../../shared/hooks/use-load'
import { usePages } from '../../../shared/hooks/use-pages'
import { useSafeSubmit } from '../../../shared/hooks/use-safe-submit'
import { formatMoney, formatTime } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'
import { MoneyInput } from '../../../shared/ui/money-input'
import { OlderButton } from '../../../shared/ui/older-button'
import { UnansweredNotice } from '../../../shared/ui/unanswered-notice'
import { t } from '../../../shared/i18n/t'

export function CashPage() {
  const shifts = usePages<CashShiftSummary>('/cash-shifts', (s) => s.id)
  const locations = useLoad<Location[]>('/locations')
  const opening = useSafeSubmit<{ locationId: string; register: string; openingFloat: string }, CashShift>('cash shift', '/cash-shifts')
  const [locationId, setLocationId] = useState('')
  const [register, setRegister] = useState('Main')
  const [openingFloat, setOpeningFloat] = useState('')
  const show = (shift: CashShift) => (window.location.hash = `#/cash/${shift.id}`)

  return (
    <>
      <h1>{t('Cash shifts')}</h1>
      <p className="muted">
        {t('All cash belongs to a shift: from the money that is in the drawer when you open it until you count it at the end.')}
      </p>
      {opening.unanswered && (
        <UnansweredNotice what={t('cash shift')} onRetry={() => void opening.retry(show)} onDiscard={opening.discard} />
      )}
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void opening.submit({ locationId, register, openingFloat }, show)
        }}
      >
        <LocationSelect locations={locations.data} value={locationId} onChange={setLocationId} error={fieldError(opening.error, 'locationId')} />
        <Field label={t('Cash register')} error={fieldError(opening.error, 'register')}>
          <input value={register} onChange={(e) => setRegister(e.target.value)} maxLength={50} />
        </Field>
        <Field label={t('Cash in the drawer now')} error={fieldError(opening.error, 'openingFloat')}>
          <MoneyInput value={openingFloat} onChange={setOpeningFloat} required />
        </Field>
        <button disabled={opening.busy || opening.unanswered}>{t('Open shift')}</button>
        <ErrorBox error={opening.error} />
      </form>
      <ErrorBox error={shifts.error ?? locations.error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Opened')}</th>
              <th>{t('Location')}</th>
              <th>{t('Register')}</th>
              <th>{t('Closed')}</th>
              <th className="number">{t('Expected')}</th>
              <th className="number">{t('Counted')}</th>
              <th className="number">{t('Difference')}</th>
            </tr>
          </thead>
          <tbody>
            {shifts.items?.map((s) => (
              <tr key={s.id}>
                <td>
                  <a href={`#/cash/${s.id}`}>{formatTime(s.openedAt)}</a>
                </td>
                <td>{locations.data?.find((l) => l.id === s.locationId)?.name}</td>
                <td>{s.register}</td>
                <td>{s.closedAt ? formatTime(s.closedAt) : t('Open')}</td>
                <td className="number">{s.expectedCash && formatMoney(s.expectedCash)}</td>
                <td className="number">{s.countedCash && formatMoney(s.countedCash)}</td>
                <td className="number">{s.difference && formatMoney(s.difference)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <OlderButton list={shifts} />
    </>
  )
}
