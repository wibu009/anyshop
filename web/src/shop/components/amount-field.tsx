import { useState } from 'react'
import { formatQuantity, isDivided, readQuantity, roundQuantity, signOf, type Unit } from '../../shared/lib/units'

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
  const finish = () => {
    const wanted = roundQuantity(Number(readQuantity(typed ?? '')))
    if (wanted > 0) onChange(Math.min(wanted, most))
    setTyped(undefined)
  }
  return (
    <span className="amount-typed">
      <input value={typed ?? formatQuantity(String(value))} inputMode="decimal" size={6} onChange={(e) => setTyped(e.target.value)} onBlur={finish} onKeyDown={(e) => e.key === 'Enter' && finish()} />
      <span aria-hidden="true">{signOf(unit)}</span>
    </span>
  )
}
