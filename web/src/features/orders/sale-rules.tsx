import type { AppliedRule } from './types'
import { formatMoney } from '../../shared/lib/format'

/** Whether the rules of the shop allow the sale: nothing refuses it, and everything is confirmed. */
export const isAllowed = (rules: AppliedRule[], confirmed: string[]) => rules.every((r) => r.do !== 'Refuse' && (r.do !== 'Confirm' || confirmed.includes(r.key)))

/** What the rules of the shop say about a sale: what got cheaper, what to tell the customer, and what to check first. */
export function SaleRules({ rules, currency, confirmed, onConfirm }: { rules: AppliedRule[]; currency: string; confirmed: string[]; onConfirm: (keys: string[]) => void }) {
  if (rules.length === 0) return null
  return (
    <ul className="sale-rules" aria-label="Rules of the shop">
      {rules.map((rule) => (
        <li key={rule.key} data-kind={rule.do}>
          {rule.do === 'Confirm' ? (
            <label>
              <input type="checkbox" checked={confirmed.includes(rule.key)} onChange={(e) => onConfirm(e.target.checked ? [...confirmed, rule.key] : confirmed.filter((k) => k !== rule.key))} />
              {rule.text}
            </label>
          ) : rule.text ? (
            <span role={rule.do === 'Refuse' ? 'alert' : undefined}>{rule.text}</span>
          ) : (
            <>
              <span>{rule.name}</span>
              {rule.amount !== '0' && <strong>−{formatMoney(rule.amount, currency)}</strong>}
            </>
          )}
        </li>
      ))}
    </ul>
  )
}
