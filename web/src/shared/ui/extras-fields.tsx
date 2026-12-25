import { useId } from 'react'
import { extrasOf, toggleExtra, type ExtraGroup } from '../lib/extras'
import { formatMoney } from '../lib/format'
import { t } from '../i18n/t'

interface Props {
  groups: ExtraGroup[]
  chosen?: string[]
  onChange: (chosen: string[]) => void
  currency?: string
  /** Missing if a note makes no sense, such as for a book. */
  note?: { value: string; onChange: (note: string) => void }
  /** The product, where several of these stand below each other. */
  name?: string
}

/** Toppings, less ice and a note: what a customer chooses for one piece. */
export function ExtrasFields({ groups, chosen: all = [], onChange, currency, note, name }: Props) {
  const id = useId()
  // What the shop offers no more leaves the line with the next tap.
  const chosen = extrasOf(groups, all).map((e) => e.id)
  return (
    <>
      {groups.map((group) => {
        const count = extrasOf([group], chosen).length
        return (
          <fieldset key={group.key} className="choices extras">
            <legend>
              {group.name}
              {name && <span className="spoken">, {name}</span>} <span className="muted">{group.required ? t('(please choose)') : group.most > 1 ? t('(up to {most})', { most: group.most }) : ''}</span>
            </legend>
            {group.items.map((item) => {
              const isChosen = chosen.includes(`${group.key}/${item.key}`)
              return (
                <label key={item.key}>
                  <input
                    type={group.required && group.most === 1 ? 'radio' : 'checkbox'}
                    name={`${id}-${group.key}`}
                    checked={isChosen}
                    disabled={!isChosen && group.most > 1 && count >= group.most}
                    onChange={() => onChange(toggleExtra(group, chosen, item))}
                  />
                  <span>
                    {item.name}
                    {Number(item.price) > 0 && ` +${formatMoney(item.price, currency)}`}
                  </span>
                </label>
              )
            })}
          </fieldset>
        )
      })}
      {note && (
        <input
          className="line-note"
          aria-label={name ? t('Note for {name}', { name }) : t('Note')}
          placeholder={t('Note, such as “not too hot”')}
          maxLength={200}
          value={note.value}
          onChange={(e) => note.onChange(e.target.value)}
        />
      )}
    </>
  )
}
