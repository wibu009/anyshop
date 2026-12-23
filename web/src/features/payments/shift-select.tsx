import type { CashShiftSummary } from './types'
import { useLoad } from '../../shared/hooks/use-load'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field } from '../../shared/ui/field'

export function useOpenShifts() {
  return useLoad<CashShiftSummary[]>('/cash-shifts?open=true')
}

/** Says where the cash goes. Only asks if there is a choice. */
export function ShiftSelect(props: {
  shifts: ReturnType<typeof useOpenShifts>
  locationId: string
  value: string
  onChange: (id: string) => void
}) {
  const { shifts, locationId, value, onChange } = props
  const open = shifts.data?.filter((s) => s.locationId === locationId)
  if (!open) return <ErrorBox error={shifts.error} />
  if (open.length === 0) {
    return (
      <p className="warning">
        No cash shift is open at this location. <a href="#/cash">Open one</a> before taking or paying out cash.
      </p>
    )
  }
  if (open.length === 1) return <p className="muted">Cash register: {open[0]!.register}</p>
  return (
    <Field label="Cash register">
      <select value={value} onChange={(e) => onChange(e.target.value)} required>
        <option value="">Choose…</option>
        {open.map((s) => (
          <option key={s.id} value={s.id}>
            {s.register}
          </option>
        ))}
      </select>
    </Field>
  )
}
