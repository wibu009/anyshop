import { useEffect, useRef, useState } from 'react'
import { blockGroups, BlockPicture, PagePicture } from './block-picture'
import { FieldInputs } from './field-input'
import type { Device } from './preview-frame'
import { blocksOf, type DesignFields } from './types'
import { useSortable } from './use-sortable'
import type { ProductType } from '../catalog/types'
import { inMyLanguage } from '../configuration/starter'
import type { Item, Preset } from '../configuration/types'
import { Sign } from '../../admin/sign'
import { t } from '../../shared/i18n/t'
import { say } from '../../shared/i18n/say'

/** What the panel shows instead of the list of blocks. */
export type PagesView = { is: 'add'; at: number } | { is: 'ready' } | { is: 'page' } | { is: 'new' } | undefined

interface Props {
  fields: DesignFields
  types: ProductType[]
  pages: Record<string, Item>
  pageKey: string
  presets: Preset[]
  selected: number | undefined
  view: PagesView
  device: Device
  onView: (view: PagesView) => void
  onOpen: (key: string) => void
  onSelect: (index: number | undefined) => void
  onChange: (what: string, edit: (pages: Record<string, Item>) => Record<string, Item>) => void
}

const keyOf = (title: string) =>
  title
    .toLowerCase()
    .replaceAll('đ', 'd')
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
    .slice(0, 50)

const groups = blockGroups({ selling: t('Sell'), telling: t('Tell'), showing: t('Show'), helping: t('Help and order') })
const rowHeight = 48

function Head({ title, onBack, children }: { title: string; onBack: () => void; children?: React.ReactNode }) {
  return (
    <div className="panel-head">
      <button type="button" className="icon" aria-label={t('All blocks')} title={t('All blocks')} onClick={onBack}>
        <Sign name="back" />
      </button>
      <h2>{title}</h2>
      {children}
    </div>
  )
}

function NewPage({ taken, onAdd, onBack }: { taken: string[]; onAdd: (key: string, title: string) => void; onBack: () => void }) {
  const [title, setTitle] = useState('')
  const key = keyOf(title)
  return (
    <>
      <Head title={t('New page')} onBack={onBack} />
      <form
        onSubmit={(e) => {
          e.preventDefault()
          if (key && !taken.includes(key)) onAdd(key, title.trim())
        }}
      >
        <div className="design-field">
          <label htmlFor="new-page">{t('Name of the page')}</label>
          <input id="new-page" autoFocus value={title} onChange={(e) => setTitle(e.target.value)} placeholder={t('About us')} maxLength={80} required />
          {key && <small className="muted">{taken.includes(key) ? t('There is a page with this address already.') : t('Its address is /{key}', { key })}</small>}
        </div>
        <button disabled={!key || taken.includes(key)}>{t('Add page')}</button>
      </form>
    </>
  )
}

/** Two moves are two steps to undo, however quickly somebody makes them. Only typing and sliders are one step. */
const once = (what: string) => `${what} ${crypto.randomUUID()}`

/** Moves, copies and removes blocks. The list, the open block and the page itself all use the same. */
export function blockEdits(onChange: Props['onChange'], pageKey: string, onSelect: Props['onSelect']) {
  const setPage = (what: string, edit: (page: Item) => Item) => onChange(`${pageKey} ${what}`, (all) => ({ ...all, [pageKey]: edit(all[pageKey] ?? { title: t('Home'), inMenu: false, blocks: [] }) }))
  const setBlocks = (what: string, edit: (blocks: Item[]) => Item[]) => setPage(what, (p) => ({ ...p, blocks: edit(blocksOf(p)) }))
  return {
    setPage,
    setBlocks,
    move(from: number, to: number, selects = true) {
      setBlocks(once('move'), (all) => {
        const next = [...all]
        const [item] = next.splice(from, 1)
        return item ? next.toSpliced(to, 0, item) : all
      })
      onSelect(selects ? to : undefined)
    },
    copy(index: number) {
      setBlocks(once('copy'), (all) => (all[index] ? all.toSpliced(index + 1, 0, structuredClone(all[index])) : all))
      onSelect(index + 1)
    },
    remove(index: number) {
      setBlocks(once('remove'), (all) => all.toSpliced(index, 1))
      onSelect(undefined)
    },
  }
}

/** Keeps the keyboard where the work is: on a block that moved, and at the top of what just opened. */
function usePlace(open: string) {
  const [said, setSaid] = useState('')
  const next = useRef<[row: number, button: number]>(undefined)
  const before = useRef(open)
  useEffect(() => {
    if (next.current) {
      const [row, button] = next.current
      next.current = undefined
      const buttons = document.querySelectorAll<HTMLButtonElement>(`.block-list li:nth-child(${row + 1}) .icons button`)
      ;[buttons[button], buttons[1 - button]].find((b) => b && !b.disabled)?.focus()
    } else if (before.current !== open && (document.activeElement === document.body || document.activeElement === null)) {
      document.querySelector<HTMLElement>('.studio-panel .panel-head button')?.focus()
    }
    before.current = open
  })
  return {
    said,
    follow(row: number, button: number) {
      next.current = [row, button]
      setSaid(t('The block is now number {number}.', { number: row + 1 }))
    },
  }
}

/** Builds pages from blocks. */
export function PagesPanel({ fields, types, pages, pageKey, presets, selected, view, device, onView, onOpen, onSelect, onChange }: Props) {
  const page = pages[pageKey]
  const blocks = page ? blocksOf(page) : []
  const block = selected === undefined ? undefined : blocks[selected]
  const definition = fields.blocks.find((b) => b.type === block?.type)
  const { setPage, setBlocks, move, copy, remove } = blockEdits(onChange, pageKey, onSelect)
  const isFull = blocks.length >= fields.mostBlocks
  const place = usePlace(`${pageKey} ${view?.is} ${selected}`)
  const sort = useSortable(blocks, (from, to) => move(from, to, false))
  const back = () => onView(undefined)
  const nameOf = (type: unknown) => say(fields.blocks.find((d) => d.type === type)?.name ?? String(type))

  if (view?.is === 'new') {
    return (
      <NewPage
        taken={Object.keys(pages)}
        onBack={back}
        onAdd={(key, title) => {
          onChange(once('add page'), (all) => ({ ...all, [key]: { title, blocks: [] } }))
          back()
          onOpen(key)
        }}
      />
    )
  }

  if (view?.is === 'page' && page) {
    return (
      <>
        <Head title={t('About this page')} onBack={back} />
        <FieldInputs fields={fields.page} value={page} types={types} onChange={(key, value) => setPage(key, (p) => ({ ...p, [key]: value }))} />
        {pageKey !== 'home' && !pageKey.includes(':') && (
          <button
            type="button"
            className="secondary"
            onClick={() => {
              onChange(once('remove page'), (all) => Object.fromEntries(Object.entries(all).filter(([key]) => key !== pageKey)))
              back()
              onOpen('home')
            }}
          >
            {t('Remove this page')}
          </button>
        )}
      </>
    )
  }

  if (view?.is === 'ready') {
    return (
      <>
        <Head title={t('Ready pages')} onBack={back} />
        <p className="muted">{t('It replaces the blocks of this page. You can undo it.')}</p>
        <div className="page-choices">
          {presets
            .filter((p) => p.kind === 'Page' && p.home)
            .map((preset) => (
              <button
                key={preset.key}
                type="button"
                className="tile-choice"
                title={say(preset.description)}
                onClick={() =>
                  void inMyLanguage(blocksOf(preset.home!)).then((ready) => {
                    setPage(`ready ${preset.key}`, (p) => ({ ...p, blocks: structuredClone(ready) }))
                    back()
                  })
                }
              >
                <PagePicture types={blocksOf(preset.home!).map((b) => String(b.type))} />
                <strong>{say(preset.name)}</strong>
              </button>
            ))}
        </div>
      </>
    )
  }

  if (view?.is === 'add') {
    const known = groups.flatMap(([, all]) => all)
    const others = fields.blocks.filter((b) => !known.includes(b.type)).map((b) => b.type)
    return (
      <>
        <Head title={t('Choose a block')} onBack={back} />
        {[...groups, [t('Other'), others] as [string, string[]]].map(([name, all]) => {
          const choices = all.flatMap((type) => fields.blocks.find((b) => b.type === type) ?? [])
          return (
            choices.length > 0 && (
              <section key={name}>
                <h3>{name}</h3>
                <div className="block-choices">
                  {choices.map((d) => (
                    <button
                      key={d.type}
                      type="button"
                      className="tile-choice"
                      title={say(d.description)}
                      onClick={() => {
                        // A title of its own shows at once where the block is and what to write there.
                        setBlocks(once('add'), (blocks) => blocks.toSpliced(view.at, 0, { type: d.type, ...(d.fields.some((f) => f.key === 'title') && { title: say(d.name) }) }))
                        back()
                        onSelect(view.at)
                      }}
                    >
                      <BlockPicture type={d.type} />
                      <strong>{say(d.name)}</strong>
                    </button>
                  ))}
                </div>
              </section>
            )
          )
        })}
      </>
    )
  }

  if (block && definition) {
    return (
      <>
        <Head title={say(definition.name)} onBack={() => onSelect(undefined)}>
          <span className="icons">
            <button type="button" className="icon" aria-label={t('Up')} title={t('Up')} disabled={selected === 0} onClick={() => move(selected!, selected! - 1)}>
              <Sign name="up" />
            </button>
            <button type="button" className="icon" aria-label={t('Down')} title={t('Down')} disabled={selected === blocks.length - 1} onClick={() => move(selected!, selected! + 1)}>
              <Sign name="down" />
            </button>
            <button type="button" className="icon" aria-label={t('Copy')} title={t('Copy')} disabled={isFull} onClick={() => copy(selected!)}>
              <Sign name="copy" />
            </button>
            <button type="button" className="icon" aria-label={t('Remove')} title={t('Remove')} onClick={() => remove(selected!)}>
              <Sign name="bin" />
            </button>
          </span>
        </Head>
        <p role="status" className="only-heard">{t('Block {number} of {count}', { number: selected! + 1, count: blocks.length })}</p>
        {(block.device === 'phone' && device === 'Computer') || (block.device === 'phone' && device === 'Tablet') || (block.device === 'wide' && device === 'Phone') ? <p className="warning">{t('The preview does not show this block, because it is not for this size of screen.')}</p> : null}
        <FieldInputs
          key={`${pageKey}-${selected}`}
          fields={definition.fields}
          value={block}
          types={types}
          onChange={(key, value) => setBlocks(`${selected} ${key}`, (all) => all.map((b, i) => (i === selected ? { ...b, [key]: value } : b)))}
        />
      </>
    )
  }

  return (
    <>
      <div className="panel-head">
        <h2>{t('Blocks of this page')}</h2>
        <span className="icons">
          {page && (
            <button type="button" className="icon" aria-label={t('About this page')} title={t('About this page')} onClick={() => onView({ is: 'page' })}>
              <Sign name="setup" />
            </button>
          )}
        </span>
      </div>
      {blocks.length === 0 && <p className="muted">{t('This page is empty. Begin with a ready page, or add the first block.')}</p>}
      <ol className="block-list" ref={sort.list} data-dragging={sort.dragged !== undefined || undefined}>
        {blocks.map((b, index) => (
          <li key={index} style={sort.styleOf(index, rowHeight)} data-dragged={sort.dragged === index || undefined}>
            <span className="grip" onPointerDown={sort.grab(index)} title={t('Drag it to another place')}>
              <Sign name="grip" />
            </span>
            <button type="button" className="block-row" onClick={() => onSelect(index)}>
              <BlockPicture type={String(b.type)} />
              <span>
                <strong>{nameOf(b.type)}</strong>
                <small>{String(b.title ?? b.text ?? '').slice(0, 60)}</small>
              </span>
            </button>
            <span className="icons">
              <button type="button" className="icon" aria-label={t('Move block {index} up', { index: index + 1 })} disabled={index === 0} onClick={() => (move(index, index - 1, false), place.follow(index - 1, 0))}>
                <Sign name="up" />
              </button>
              <button type="button" className="icon" aria-label={t('Move block {index} down', { index: index + 1 })} disabled={index === blocks.length - 1} onClick={() => (move(index, index + 1, false), place.follow(index + 1, 1))}>
                <Sign name="down" />
              </button>
            </span>
          </li>
        ))}
      </ol>
      <div className="panel-actions">
        <p role="status" className="only-heard">{place.said}</p>
        {isFull && <p className="muted">{t('A page can have at most {most} blocks.', { most: fields.mostBlocks })}</p>}
        <button type="button" disabled={isFull} onClick={() => onView({ is: 'add', at: blocks.length })}>
          <Sign name="plus" /> {t('Add a block')}
        </button>
        <button type="button" className="secondary" onClick={() => onView({ is: 'ready' })}>
          {t('Start from a ready page')}
        </button>
      </div>
    </>
  )
}
