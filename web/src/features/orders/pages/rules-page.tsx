import { useState } from 'react'
import { RuleBuilder } from '../rule-builder'
import { ruleTemplates } from '../rule-templates'
import type { ProductType } from '../../catalog/types'
import { createDraft } from '../../configuration/create-draft'
import type { RuleValue } from '../../offline/rules'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { shopDecimals } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

interface ShopRule {
  key: string
  name: string
  sentence: string
  value: RuleValue
  /** How many orders used its code. */
  uses: number | null
  /** Why it does not count. */
  problem: string | null
}

/** What the shop decides itself about selling, without code. */
export function RulesPage() {
  const rules = useLoad<ShopRule[]>('/rules')
  const types = useLoad<ProductType[]>('/product-types')
  const [editing, setEditing] = useState<{ key?: string; value: RuleValue }>()
  const { busy, error, run } = useAction()
  const kinds = types.data?.map((t) => t.key) ?? []
  const amount = (vnd: number) => (shopDecimals() === 0 ? vnd : vnd / 10_000)
  const edit = (next?: typeof editing) => {
    setEditing(next)
    window.scrollTo(0, 0)
  }

  if (editing)
    return (
      <>
        <h1>{editing.key ? t('Change “{name}”', { name: editing.value.name }) : t('New rule')}</h1>
        <RuleBuilder ruleKey={editing.key} start={editing.value} taken={rules.data?.map((r) => r.key) ?? []} onCancel={() => edit()} />
      </>
    )
  return (
    <>
      <h1>{t('Shop rules')}</h1>
      <p className="muted">{t('Your own rules for selling, without code. They work at the counter, in the web shop and on tills without a connection. A change is a draft first, and counts for new sales once you publish it.')}</p>
      <ErrorBox error={rules.error ?? types.error ?? error} />
      {rules.data?.length === 0 && <p>{t('There are none yet. Start with one of these.')}</p>}
      {rules.data && rules.data.length > 0 && (
        <ul className="rule-list">
          {rules.data.map((rule) => (
            <li key={rule.key}>
              <div>
                <h2>{rule.name}</h2>
                {rule.uses !== null && <p className="muted">{t('Used {uses} times', { uses: rule.uses })}</p>}
                {rule.problem ? <p className="error">{t('This rule does not count, because this version of AnyShop cannot read it. {problem} Remove it, or make it again.', { problem: say(rule.problem) })}</p> : <p>{say(rule.sentence)}</p>}
              </div>
              <div className="tools">
                <button type="button" className="secondary" disabled={rule.problem !== null} aria-label={t('Change {name}', { name: rule.name })} onClick={() => edit({ key: rule.key, value: rule.value })}>
                  {t('Change')}
                </button>
                <button type="button" className="plain" disabled={busy} aria-label={t('Remove {name}', { name: rule.name })} onClick={() => void run(() => createDraft(t('Remove the rule “{name}”', { name: rule.name }).slice(0, 200), [{ section: 'rules', key: rule.key, value: null }]))}>
                  {t('Remove')}
                </button>
              </div>
            </li>
          ))}
        </ul>
      )}
      {types.data &&
        ruleTemplates.map(({ group, templates }) => (
          <section key={group}>
            <h2>{group}</h2>
            <div className="rule-templates">
              {templates.map((template) => (
                <button key={template.title} type="button" className="place" onClick={() => edit({ value: template.make(kinds[0] ?? '', kinds[1] ?? kinds[0] ?? '', amount, 1 / 10 ** shopDecimals()) })}>
                  <strong>{template.title}</strong>
                  <span className="muted">{template.hint}</span>
                </button>
              ))}
            </div>
          </section>
        ))}
    </>
  )
}
