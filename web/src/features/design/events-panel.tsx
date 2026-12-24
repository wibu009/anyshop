import { useState } from 'react'
import { eventIdeas, lookOver, overlapOf, stateOf, windowOf, type EventIdea } from './events'
import { FieldInputs, MomentInput } from './field-input'
import { LookChoices } from './looks'
import { blocksOf, type DesignFields } from './types'
import type { ProductType } from '../catalog/types'
import type { Item, Preset } from '../configuration/types'
import { shopTimeZone } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'
import { language } from '../../shared/i18n/language'

interface Props {
  fields: DesignFields
  types: ProductType[]
  presets: Preset[]
  events: Record<string, Item>
  /** The normal look. */
  theme: Item
  /** The normal start page, to begin with. */
  home?: Item
  selected: string | undefined
  onSelect: (key: string | undefined) => void
  onChange: (what: string, edit: (events: Record<string, Item>) => Record<string, Item>) => void
  onEditHome: (key: string) => void
}

const formatDate = (moment: unknown) => new Date(String(moment)).toLocaleDateString(language, { day: 'numeric', month: 'short', year: 'numeric', timeZone: shopTimeZone() })

function formatDays(event: Item) {
  const [first, last] = [formatDate(event.from), formatDate(new Date(Date.parse(String(event.to)) - 1))]
  return first === last ? first : t('{from} to {to}', { from: first, to: last })
}
const tones = { Now: 'good', Planned: 'wait', Over: undefined }
const stateNames = { Now: t('Now'), Planned: t('Planned'), Over: t('Over') }
/** What an event usually changes besides its look. */
const extras = ['announcement', 'falling']

function freeKey(wanted: string, events: Record<string, Item>) {
  if (!events[wanted]) return wanted
  for (let i = 2; ; i++) if (!events[`${wanted}-${i}`]) return `${wanted}-${i}`
}

/** Events of the year: another look for some time, that comes and goes by itself. */
export function EventsPanel({ fields, types, presets, events, theme: normal, home, selected, onSelect, onChange, onEditHome }: Props) {
  const [isChoosing, setIsChoosing] = useState(false)
  const event = selected === undefined ? undefined : events[selected]
  const add = (idea?: EventIdea) => {
    const key = freeKey(idea?.key ?? 'event', events)
    const look = presets.find((p) => p.key === idea?.look)?.theme
    const begin = idea ?? { key, name: t('My event'), on: (now: Date) => new Date(now.getTime() + 7 * 86_400_000), before: 0, after: 2, theme: {} }
    onChange(t('add event {key}', { key }), (all) => ({ ...all, [key]: { name: begin.name, ...windowOf(begin), theme: { ...(look && lookOver(normal, look, fields.theme)), ...begin.theme } } }))
    setIsChoosing(false)
    onSelect(key)
  }

  if (selected !== undefined && event) {
    const set = (what: string, edit: (event: Item) => Item) => onChange(`${selected} ${what}`, (all) => ({ ...all, [selected]: edit(all[selected]!) }))
    const theme = (event.theme as Item | undefined) ?? {}
    // What the event does not say is like every day.
    const seen = { ...normal, ...theme }
    const setTheme = (key: string, value: unknown) => set(`theme ${key}`, (e) => ({ ...e, theme: { ...(e.theme as Item), [key]: value } }))
    const keep = Object.fromEntries(extras.flatMap((key) => (theme[key] === undefined ? [] : [[key, theme[key]]])))
    const other = overlapOf(selected, events)
    return (
      <>
        <div className="tools">
          <button type="button" className="secondary" onClick={() => onSelect(undefined)}>
            {t('All events')}
          </button>
          <button
            type="button"
            className="plain"
            onClick={() => {
              onChange(t('remove event {selected}', { selected }), (all) => Object.fromEntries(Object.entries(all).filter(([key]) => key !== selected)))
              onSelect(undefined)
            }}
          >
            {t('Remove this event')}
          </button>
        </div>
        <h2>{String(event.name)}</h2>
        <div className="design-field">
          <label htmlFor="event-name">{t('Name')}</label>
          <input id="event-name" value={String(event.name)} maxLength={80} onChange={(e) => set('name', (old) => ({ ...old, name: e.target.value }))} />
          <small className="muted">{t('Only people who work here see it.')}</small>
        </div>
        <div className="design-field">
          <label htmlFor="event-from">{t('Starts')}</label>
          <MomentInput id="event-from" value={String(event.from ?? '')} onChange={(from) => set('from', (old) => ({ ...old, from }))} />
        </div>
        <div className="design-field">
          <label htmlFor="event-to">{t('Ends')}</label>
          <MomentInput id="event-to" value={String(event.to ?? '')} onChange={(to) => set('to', (old) => ({ ...old, to }))} />
          <small className="muted">{t('From this moment on, the shop looks like before.')}</small>
        </div>
        <p className="muted">{shopTimeZone() ? t('Both are times of the shop ({shopTimeZone}).', { shopTimeZone: shopTimeZone() }) : null}</p>
        {String(event.from) >= String(event.to) && <p className="error">{t('It has to end after it starts.')}</p>}
        {other && <p className="error">{t('“{name}” happens at the same time. Only one event can happen at a time.', { name: String(other.name) })}</p>}

        <h3>{t('What changes')}</h3>
        <FieldInputs fields={fields.theme.filter((f) => extras.includes(f.key)).map((f) => ({ ...f, group: t('Event') }))} value={seen} types={types} onChange={setTheme} />
        <details className="field-group">
          <summary>{t('Another look')}</summary>
          <button type="button" className="secondary" onClick={() => set('look', (e) => ({ ...e, theme: keep }))}>
            {t('Keep the normal look')}
          </button>
          <LookChoices presets={presets} fields={fields.theme} onChoose={(look) => set('look', (e) => ({ ...e, theme: { ...lookOver(normal, look, fields.theme), ...keep } }))} />
        </details>
        <details className="field-group">
          <summary>{t('Every detail of the look')}</summary>
          <p className="muted">{t('What you do not touch stays like every day, or like the look above.')}</p>
          <FieldInputs fields={fields.theme.filter((f) => !extras.includes(f.key))} value={seen} types={types} onChange={setTheme} />
        </details>
        <h3>{t('Lower prices')}</h3>
        <p className="muted">{t('They count from the first moment to the last one. The preview still shows the normal prices.')}</p>
        <FieldInputs
          fields={fields.event.filter((f) => f.key === 'prices' || (f.key === 'where' && ((event.prices as Item[] | undefined)?.length ?? 0) > 0))}
          value={event}
          types={types}
          onChange={(key, value) => set(key, (e) => ({ ...e, [key]: value }))}
        />
        <h3>{t('Start page')}</h3>
        {event.home ? (
          <div className="tools">
            <button type="button" className="secondary" onClick={() => onEditHome(selected)}>
              {t('Edit the start page of this event')}
            </button>
            <button type="button" className="plain" onClick={() => set('home', (e) => Object.fromEntries(Object.entries(e).filter(([key]) => key !== 'home')))}>
              {t('Use the normal one')}
            </button>
          </div>
        ) : (
          <button
            type="button"
            className="secondary"
            onClick={() => {
              set('home', (e) => ({ ...e, home: { title: t('Home'), inMenu: false, blocks: home ? structuredClone(blocksOf(home)) : [] } }))
              onEditHome(selected)
            }}
          >
            {t('Make another start page for this event')}
          </button>
        )}
      </>
    )
  }

  const sorted = Object.entries(events).sort(([, a], [, b]) => String(a.from).localeCompare(String(b.from)))
  return (
    <>
      <h2>{t('Events of the year')}</h2>
      <p className="muted">{t('The shop puts on another look and takes it off again by itself. Publish it once, days or months before.')}</p>
      <ul className="event-list">
        {sorted.map(([key, e]) => {
          const state = stateOf(e)
          return (
            <li key={key}>
              <button type="button" className="secondary" onClick={() => onSelect(key)}>
                <strong>{String(e.name)}</strong>
                <span className="muted">{formatDays(e)}</span>
                <span className="state" data-tone={tones[state]}>
                  {stateNames[state]}
                </span>
              </button>
            </li>
          )
        })}
      </ul>
      {!isChoosing && (
        <button type="button" onClick={() => setIsChoosing(true)}>
          {t('Add an event')}
        </button>
      )}
      {isChoosing && (
        <div className="event-ideas">
          {eventIdeas
            .map((idea) => ({ idea, window: windowOf(idea) }))
            .toSorted((a, b) => a.window.from.localeCompare(b.window.from))
            .map(({ idea, window }) => (
              <button key={idea.key} type="button" className="secondary" onClick={() => add(idea)}>
                <strong>{idea.name}</strong>
                <span className="muted">{t('from {from}', { from: formatDate(window.from) })}</span>
              </button>
            ))}
          <button type="button" className="secondary" onClick={() => add()}>
            <strong>{t('Something else')}</strong>
            <span className="muted">{t('Begin with an empty one')}</span>
          </button>
        </div>
      )}
    </>
  )
}
