import type { ComponentProps } from 'react'
import { formatMoney, shopCurrency } from '../lib/format'

type Props = Omit<ComponentProps<'input'>, 'value' | 'onChange'> & { value: string; onChange: (value: string) => void }

/** Shows the typed amount the way the shop writes it, because 800000 and 80000 look alike. */
export function MoneyInput({ value, onChange, ...rest }: Props) {
  return (
    <>
      <input {...rest} value={value} inputMode="decimal" onChange={(e) => onChange(e.target.value)} />
      {/^\d{4,}(\.\d+)?$/.test(value) && <small className="muted"> {formatMoney(value, shopCurrency())}</small>}
    </>
  )
}
