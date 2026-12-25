import { useId, useState } from 'react'
import { toMoment } from './events'
import { PicturePicker } from './picture-picker'
import { pictureUrl } from './pictures'
import type { Field } from './types'
import type { Product, ProductType } from '../catalog/types'
import type { Item } from '../configuration/types'
import { useLoad } from '../../shared/hooks/use-load'
import { fromWall, toWall } from '../../shared/lib/shop-time'
import { t } from '../../shared/i18n/t'
import { say } from '../../shared/i18n/say'

interface Props {
  field: Field
  value: unknown
  types: ProductType[]
  onChange: (value: unknown) => void
}

function ImageInput({ value, onChange, label }: { value: string; onChange: (value: string) => void; label: string }) {
  const [isChoosing, setIsChoosing] = useState(false)
  return (
    <div className="image-input">
      {value && <img src={pictureUrl(value)} alt="" />}
      <button type="button" className="secondary" aria-label={t('Choose: {label}', { label })} onClick={() => setIsChoosing(true)}>
        {value ? t('Change') : t('Choose a picture')}
      </button>
      {value && (
        <button type="button" className="plain" aria-label={t('Remove: {label}', { label })} onClick={() => onChange('')}>
          {t('Remove')}
        </button>
      )}
      {isChoosing && (
        <PicturePicker
          onClose={() => setIsChoosing(false)}
          onChoose={(media) => {
            onChange(media.id)
            setIsChoosing(false)
          }}
        />
      )}
    </div>
  )
}

function ListInput({ field, value, types, onChange }: Props) {
  const items = value as Item[]
  const replace = (index: number, change: (item: Item) => Item | undefined) =>
    onChange(items.flatMap((item, i) => (i === index ? (change(item) ?? []) : item)))
  const move = (index: number, by: number) => {
    const next = [...items]
    const [item] = next.splice(index, 1)
    next.splice(index + by, 0, item!)
    onChange(next)
  }
  return (
    <fieldset className="list-input">
      <legend>{say(field.name)}</legend>
      {items.map((item, index) => (
        <details key={index} open={items.length < 4}>
          <summary>
            {index + 1}. {String(item.title ?? item.question ?? item.label ?? item.text ?? item.name ?? item.caption ?? (item.percent === undefined ? '' : t('{percent}% off', { percent: String(item.percent) }))).slice(0, 40)}
          </summary>
          <FieldInputs fields={field.fields ?? []} value={item} types={types} onChange={(key, next) => replace(index, (old) => ({ ...old, [key]: next }))} />
          <div className="tools">
            <button type="button" className="plain" disabled={index === 0} onClick={() => move(index, -1)}>
              {t('Up')}
            </button>
            <button type="button" className="plain" disabled={index === items.length - 1} onClick={() => move(index, 1)}>
              {t('Down')}
            </button>
            <button type="button" className="plain" onClick={() => replace(index, () => undefined)}>
              {t('Remove')}
            </button>
          </div>
        </details>
      ))}
      <button type="button" className="secondary" disabled={items.length >= (field.maxItems ?? 0)} onClick={() => onChange([...items, {}])}>
        {t('Add to {name}', { name: say(field.name).toLowerCase() })}
      </button>
    </fieldset>
  )
}

/** Finds a product by its name. The list of the browser narrows down while somebody types. */
function ProductInput({ id, value, onChange }: { id: string; value: string; onChange: (value: string) => void }) {
  const { data } = useLoad<Product[]>('/products')
  const [typed, setTyped] = useState<string>()
  // Two products can have the same name.
  const labelOf = (p: Product) => `${p.name} (${p.variants[0]?.sku})`
  const labels = new Map(data?.map((p) => [labelOf(p), p.id]))
  const find = (text: string) => {
    const same = data?.filter((p) => p.name === text) ?? []
    return labels.get(text) ?? (same.length === 1 ? same[0]!.id : '')
  }
  const chosen = data?.find((p) => p.id === value)
  return (
    <>
      <input
        id={id}
        list={`${id}-products`}
        value={typed ?? (chosen ? labelOf(chosen) : '')}
        placeholder={t('Type a name')}
        aria-invalid={!value}
        onChange={(e) => {
          setTyped(e.target.value)
          onChange(find(e.target.value))
        }}
        // From here on, the field shows what is really chosen, also after the rows have moved.
        onBlur={() => setTyped(undefined)}
      />
      <datalist id={`${id}-products`}>
        {[...labels.keys()].map((label) => <option key={label} value={label} />)}
      </datalist>
      {data && !value && <small className="field-error">{t('Choose a product from the list.')}</small>}
    </>
  )
}

/** Everybody who works here means the time of the shop, wherever they are. */
export function MomentInput({ id, value, onChange }: { id: string; value: string; onChange: (value: string) => void }) {
  return <input id={id} type="datetime-local" value={value && toWall(new Date(value))} onChange={(e) => onChange(e.target.value ? toMoment(fromWall(e.target.value)) : '')} />
}

/** Up to three short words are all in sight at once. */
const isShort = (field: Field) => (field.choices?.length ?? 9) <= 3 && field.choices!.reduce((sum, c) => sum + say(c.name).length + 4, 0) <= 38

/** The input follows from the kind of field, so something new on the server needs no change here. */
function FieldInput(props: Props) {
  const { field, value, types, onChange } = props
  const id = useId()
  if (field.kind === 'List') return <ListInput {...props} />
  const text = String(value ?? '')
  const input = () => {
    switch (field.kind) {
      case 'Color':
        return (
          <span className="color-input">
            <input id={id} type="color" value={text} onChange={(e) => onChange(e.target.value.toLowerCase())} />
            <code>{text}</code>
          </span>
        )
      case 'Number':
        return (
          <span className="range-input">
            <input
              id={id}
              type="range"
              min={Number(field.min)}
              max={Number(field.max)}
              step={Number(field.step)}
              value={text}
              // 1.1 + 2 × 0.02 is not exactly 1.14 for a computer.
              onChange={(e) => onChange(Number(Number(e.target.value).toFixed(4)))}
            />
            <output htmlFor={id}>
              {text}
              {say(field.unit)}
            </output>
          </span>
        )
      case 'YesNo':
        return <input id={id} type="checkbox" checked={value === true} onChange={(e) => onChange(e.target.checked)} />
      case 'Choice':
        if (isShort(field))
          return (
            <span className="segments" role="radiogroup" aria-label={say(field.name)}>
              {field.choices!.map((choice) => (
                <label key={choice.value}>
                  <input type="radio" name={id} value={choice.value} checked={text === choice.value} onChange={() => onChange(choice.value)} />
                  <span>{say(choice.name)}</span>
                </label>
              ))}
            </span>
          )
        return (
          <select id={id} value={text} onChange={(e) => onChange(e.target.value)}>
            {field.choices?.map((choice) => (
              <option key={choice.value} value={choice.value}>
                {say(choice.name)}
              </option>
            ))}
          </select>
        )
      case 'ProductType':
        return (
          <select id={id} value={text} onChange={(e) => onChange(e.target.value)}>
            <option value="">{field.onlyIf ? t('Choose…') : t('All products')}</option>
            {types.filter((t) => !t.isArchived).map((type) => (
              <option key={type.key} value={type.key}>
                {type.name}
              </option>
            ))}
          </select>
        )
      case 'Product':
        return <ProductInput id={id} value={text} onChange={onChange} />
      case 'Moment':
        return <MomentInput id={id} value={text} onChange={onChange} />
      case 'LongText':
        return <textarea id={id} rows={4} value={text} maxLength={field.maxLength ?? undefined} onChange={(e) => onChange(e.target.value)} />
      case 'Image':
        return <ImageInput value={text} onChange={onChange} label={say(field.name)} />
      default:
        return (
          <input
            id={id}
            value={text}
            maxLength={field.maxLength ?? 500}
            placeholder={field.kind === 'Link' ? t('/products or https://…') : field.kind === 'Video' ? 'https://www.youtube.com/watch?v=…' : undefined}
            onChange={(e) => onChange(field.kind === 'Link' || field.kind === 'Video' ? e.target.value.trim() : e.target.value)}
          />
        )
    }
  }
  return (
    <div className="design-field" data-kind={field.kind}>
      <label htmlFor={field.kind === 'Choice' && isShort(field) ? undefined : id}>{say(field.name)}</label>
      {input()}
      {field.description && <small className="muted">{say(field.description)}</small>}
    </div>
  )
}

/** All fields, in their groups. */
export function FieldInputs(props: { fields: Field[]; value: Item; types: ProductType[]; onChange: (key: string, value: unknown) => void }) {
  const { fields, value, types, onChange } = props
  const valueOf = (key: string) => String(value[key] ?? fields.find((f) => f.key === key)?.default)
  const shown = fields.filter((f) => !f.onlyIf || f.onlyIf.values.includes(valueOf(f.onlyIf.field)))
  const groups = [...new Set(shown.map((f) => f.group))]
  const inputs = (group: string) =>
    shown
      .filter((f) => f.group === group)
      .map((f) => <FieldInput key={f.key} field={f} value={value[f.key] ?? f.default} types={types} onChange={(next) => onChange(f.key, next)} />)
  if (groups.length === 1) return inputs(groups[0]!)
  return groups.map((group, i) => (
    <details key={group} className="field-group" open={i === 0}>
      <summary>{say(group)}</summary>
      {inputs(group)}
    </details>
  ))
}
