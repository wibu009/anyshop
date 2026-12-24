import { formatMoney } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'

/** What people usually hand over for a total: exactly that much, or the next round amounts. Never less than the total. */
export function cashAmounts(total: string): string[] {
  if (!/^\d+(\.\d+)?$/.test(total)) return []
  const [whole = '0', cents = ''] = total.split('.')
  const least = BigInt(whole) + (/[1-9]/.test(cents) ? 1n : 0n)
  if (least === 0n) return []
  const found: bigint[] = []
  const size = BigInt(10) ** BigInt(Math.max(0, least.toString().length - 2))
  for (const base of [size, size * 10n, size * 100n, size * 1000n]) {
    for (const note of [base, base * 2n, base * 5n]) {
      const amount = ((least + note - 1n) / note) * note
      if (String(amount) !== total && !found.includes(amount) && amount <= least * 10n) found.push(amount)
    }
  }
  return [total, ...found.sort((a, b) => (a < b ? -1 : 1)).slice(0, 3).map(String)]
}

export function CashAmounts({ total, value, onChoose }: { total: string; value: string; onChoose: (amount: string) => void }) {
  return (
    <div className="cash-amounts" role="group" aria-label={t('Usual amounts')}>
      {cashAmounts(total).map((amount) => (
        <button key={amount} type="button" className="secondary" aria-pressed={value === amount} onClick={() => onChoose(amount)}>
          {amount === total ? t('Exact') : formatMoney(amount)}
        </button>
      ))}
    </div>
  )
}
