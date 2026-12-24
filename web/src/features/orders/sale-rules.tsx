import { useEffect, useState } from 'react'
import type { AppliedRule } from './types'
import { formatMoney } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'

/** What somebody read and confirmed. Another text needs another confirmation. */
export interface ConfirmedRule {
  key: string
  text: string | null
}

const isConfirmed = (rule: AppliedRule, confirmed: ConfirmedRule[]) => confirmed.some((c) => c.key === rule.key && c.text === rule.text)

/** Whether the rules of the shop allow the sale: nothing refuses it, and everything is confirmed. */
export const isAllowed = (rules: AppliedRule[], confirmed: ConfirmedRule[]) => rules.every((r) => r.do !== 'Refuse' && (r.do !== 'Confirm' || isConfirmed(r, confirmed)))

/**
 * The confirmations of one sale. They end with an empty cart, and with a rule that no longer asks, so the next customer
 * is always asked again.
 */
export function useConfirmations(rules: AppliedRule[] | undefined, isEmpty: boolean) {
  const [confirmed, setConfirmed] = useState<ConfirmedRule[]>([])
  useEffect(() => {
    if (isEmpty) setConfirmed((all) => (all.length > 0 ? [] : all))
    else if (rules) setConfirmed((all) => (all.every((c) => rules.some((r) => isConfirmed(r, [c]))) ? all : all.filter((c) => rules.some((r) => isConfirmed(r, [c])))))
  }, [rules, isEmpty])
  return [confirmed, setConfirmed] as const
}

/** What the rules of the shop say about a sale: what got cheaper, what to tell the customer, and what to check first. */
export function SaleRules({ rules, currency, confirmed, onConfirm }: { rules: AppliedRule[]; currency: string; confirmed: ConfirmedRule[]; onConfirm: (all: ConfirmedRule[]) => void }) {
  if (rules.length === 0) return null
  return (
    <ul className="sale-rules" aria-label={t('Rules of the shop')}>
      {rules.map((rule) => (
        <li key={rule.key} data-kind={rule.do}>
          {rule.do === 'Confirm' ? (
            <label>
              <input
                type="checkbox"
                checked={isConfirmed(rule, confirmed)}
                onChange={(e) => onConfirm([...confirmed.filter((c) => c.key !== rule.key), ...(e.target.checked ? [{ key: rule.key, text: rule.text }] : [])])}
              />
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
