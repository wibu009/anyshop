import { useEffect, useState } from 'react'
import type { CashShiftSummary } from './types'
import { can, useUser } from '../account/user-context'
import { useLoad } from '../../shared/hooks/use-load'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field } from '../../shared/ui/field'

/**
 * The cash register that a page works with. The ID of the shift on the screen always goes to the server: if that
 * shift was closed in the meantime, the request is refused, and the cash never lands in another drawer.
 * @param refused The last error. After one, the open shifts are loaded again.
 */
export function useShift(locationId: string, refused: unknown) {
  const { data, error, reload } = useLoad<CashShiftSummary[]>('/cash-shifts?open=true')
  const [chosenId, setChosenId] = useState('')
  useEffect(() => {
    if (refused) void reload()
  }, [refused, reload])
  const open = data?.filter((s) => s.locationId === locationId)
  const shift = open?.length === 1 ? open[0] : open?.find((s) => s.id === chosenId)
  return { open, error, id: shift?.id, choose: setChosenId }
}

/** Says where the cash goes. Only asks if there is a choice. */
export function ShiftSelect({ shift }: { shift: ReturnType<typeof useShift> }) {
  const { open } = shift
  const user = useUser()
  if (!open) return <ErrorBox error={shift.error} />
  if (open.length === 0) {
    return (
      <p className="warning">
        No cash shift is open at this location.{' '}
        {can(user, 'ManageCash') ? (
          <>
            <a href="#/cash">Open one</a> before taking or paying out cash.
          </>
        ) : (
          'Ask someone who may open one, before taking or paying out cash.'
        )}
      </p>
    )
  }
  if (open.length === 1) return <p className="muted">Cash register: {open[0]!.register}</p>
  return (
    <Field label="Cash register">
      <select value={shift.id ?? ''} onChange={(e) => shift.choose(e.target.value)} required>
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
