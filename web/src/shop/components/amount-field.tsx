import { useState } from 'react'
import { isDivided, readQuantity, roundQuantity, signOf, writeQuantity, type Unit } from '../../shared/lib/units'
import { t } from '../../shared/i18n/t'

interface Props {
  unit: Unit | undefined
  value: number
  /** The most that this customer can order. */
  most: number
  onChange: (value: number) => void
}

/** Whole pieces are chosen from a list. What is sold by weight, length or volume is typed. */
export function AmountField({ unit, value, most, onChange }: Props) {
  const [typed, setTyped] = useState<string>()
  if (!isDivided(unit))
    return (
      <select value={value} onChange={(e) => onChange(Number(e.target.value))}>
        {Array.from({ length: Math.floor(most) }, (_, i) => (
          <option key={i} value={i + 1}>
            {i + 1}
          </option>
        ))}
      </select>
    )
  const wanted = typed === undefined ? value : roundQuantity(Number(readQuantity(typed)))
  const isWrong = !(wanted > 0)
  // What nobody can read stays and is marked, and the form around it does not go on. The earlier amount would be a surprise.
  const finish = () => {
    if (isWrong) return
    if (typed !== undefined) onChange(Math.min(wanted, most))
    setTyped(undefined)
  }
  return (
    <span className="amount-typed">
      <input ref={(input) => input?.setCustomValidity(isWrong ? t('Write a number, such as {example}.', { example: writeQuantity('0.5') }) : '')} aria-invalid={isWrong} value={typed ?? writeQuantity(String(value))} inputMode="decimal" size={6} onChange={(e) => setTyped(e.target.value)} onBlur={finish} onKeyDown={(e) => e.key === 'Enter' && finish()} />
      <span aria-hidden="true">{signOf(unit)}</span>
    </span>
  )
}
