import { useState } from 'react'
import { FieldInputs } from './field-input'
import { blocksOf, type DesignFields } from './types'
import type { ProductType } from '../catalog/types'
import type { Item, Preset } from '../configuration/types'
import { t } from '../../shared/i18n/t'
import { say } from '../../shared/i18n/say'

interface Props {
  fields: DesignFields
  types: ProductType[]
  pages: Record<string, Item>
  pageKey: string
  presets: Preset[]
  selected: number | undefined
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

function NewPage({ taken, onAdd }: { taken: string[]; onAdd: (key: string, title: string) => void }) {
  const [title, setTitle] = useState('')
  const key = keyOf(title)
  return (
    <form
      className="new-page"
      onSubmit={(e) => {
        e.preventDefault()
        if (!key || taken.includes(key)) return
        onAdd(key, title.trim())
        setTitle('')
      }}
    >
      <label>
        {t('New page')}
        <input value={title} onChange={(e) => setTitle(e.target.value)} placeholder={t('About us')} maxLength={80} required />
      </label>
      <button className="secondary" disabled={!key || taken.includes(key)}>
        {t('Add page')}
      </button>
      {key && <small className="muted">{taken.includes(key) ? t('There is a page with this address already.') : t('Its address is /{key}', { key })}</small>}
    </form>
  )
}

/** Builds pages from blocks. */
export function PagesPanel({ fields, types, pages, pageKey, presets, selected, onOpen, onSelect, onChange }: Props) {
  const page = pages[pageKey]
  const blocks = page ? blocksOf(page) : []
  const block = selected === undefined ? undefined : blocks[selected]
  const definition = fields.blocks.find((b) => b.type === block?.type)
  const setPage = (what: string, edit: (page: Item) => Item) => onChange(`${pageKey} ${what}`, (all) => ({ ...all, [pageKey]: edit(all[pageKey] ?? { title: t('Home'), inMenu: false, blocks: [] }) }))
  const setBlocks = (what: string, edit: (blocks: Item[]) => Item[]) => setPage(what, (p) => ({ ...p, blocks: edit(blocksOf(p)) }))
  const move = (index: number, by: number) => {
    setBlocks(`move ${index}`, (all) => {
      const next = [...all]
      const [item] = next.splice(index, 1)
      next.splice(index + by, 0, item!)
      return next
    })
    onSelect(index + by)
  }

  if (block && definition) {
    return (
      <>
        <div className="tools">
          <button type="button" className="secondary" onClick={() => onSelect(undefined)}>
            {t('All blocks')}
          </button>
          <button type="button" className="plain" disabled={selected === 0} onClick={() => move(selected!, -1)}>
            {t('Up')}
          </button>
          <button type="button" className="plain" disabled={selected === blocks.length - 1} onClick={() => move(selected!, 1)}>
            {t('Down')}
          </button>
          <button
            type="button"
            className="plain"
            onClick={() => {
              setBlocks('copy', (all) => all.toSpliced(selected! + 1, 0, structuredClone(all[selected!]!)))
              onSelect(selected! + 1)
            }}
          >
            {t('Copy')}
          </button>
          <button
            type="button"
            className="plain"
            onClick={() => {
              setBlocks('remove', (all) => all.toSpliced(selected!, 1))
              onSelect(undefined)
            }}
          >
            {t('Remove')}
          </button>
        </div>
        <h2>{say(definition.name)}</h2>
        <p className="muted">{say(definition.description)}</p>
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
      <div className="design-field">
        <label htmlFor="page-choice">{t('Page')}</label>
        <select id="page-choice" value={pageKey} onChange={(e) => onOpen(e.target.value)}>
          {!pages.home && <option value="home">{t('Start page (not designed yet)')}</option>}
          {Object.entries(pages)
            .sort(([a], [b]) => (a === 'home' ? -1 : b === 'home' ? 1 : a.localeCompare(b)))
            .map(([key, p]) => (
              <option key={key} value={key}>
                {String(p.title)} {!key.includes(':') && `(/${key === 'home' ? '' : key})`}
              </option>
            ))}
        </select>
      </div>
      <h2>{t('Blocks')}</h2>
      {blocks.length === 0 && <p className="muted">{t('This page is empty. Add the first block.')}</p>}
      <ol className="block-list">
        {blocks.map((b, index) => (
          <li key={index}>
            <button type="button" className="secondary" onClick={() => onSelect(index)}>
              <strong>{say(fields.blocks.find((d) => d.type === b.type)?.name ?? String(b.type))}</strong>
              <span className="muted">{String(b.title ?? '').slice(0, 40)}</span>
            </button>
            <button type="button" className="plain" aria-label={t('Move block {index} up', { index: index + 1 })} disabled={index === 0} onClick={() => (move(index, -1), onSelect(undefined))}>
              ↑
            </button>
            <button type="button" className="plain" aria-label={t('Move block {index} down', { index: index + 1 })} disabled={index === blocks.length - 1} onClick={() => (move(index, 1), onSelect(undefined))}>
              ↓
            </button>
          </li>
        ))}
      </ol>
      <details key={blocks.length === 0 ? 'empty' : 'full'} className="field-group" open={blocks.length === 0}>
        <summary>{t('Start from a ready page')}</summary>
        <p className="muted">{t('It replaces the blocks of this page. You can undo it.')}</p>
        <div className="page-choices">
          {presets
            .filter((p) => p.kind === 'Page' && p.home)
            .map((preset) => (
              <button key={preset.key} type="button" className="secondary" onClick={() => setPage(`ready ${preset.key}`, (p) => ({ ...p, blocks: structuredClone(blocksOf(preset.home!)) }))}>
                <strong>{say(preset.name)}</strong>
                <span className="muted">{say(preset.description)}</span>
              </button>
            ))}
        </div>
      </details>
      <details className="field-group" open={blocks.length === 0}>
        <summary>{t('Add a block')}</summary>
        <div className="block-choices">
          {fields.blocks.map((d) => (
            <button
              key={d.type}
              type="button"
              className="secondary"
              title={say(d.description)}
              onClick={() => {
                setBlocks('add', (all) => [...all, { type: d.type, ...('title' in Object.fromEntries(d.fields.map((f) => [f.key, 1])) && { title: d.name }) }])
                onSelect(blocks.length)
              }}
            >
              {say(d.name)}
            </button>
          ))}
        </div>
      </details>
      {page && (
        <details className="field-group">
          <summary>{t('About this page')}</summary>
          <FieldInputs fields={fields.page} value={page} types={types} onChange={(key, value) => setPage(key, (p) => ({ ...p, [key]: value }))} />
          {pageKey !== 'home' && !pageKey.includes(':') && (
            <button
              type="button"
              className="secondary"
              onClick={() => {
                onChange(t('remove page'), (all) => Object.fromEntries(Object.entries(all).filter(([key]) => key !== pageKey)))
                onOpen('home')
              }}
            >
              {t('Remove this page')}
            </button>
          )}
        </details>
      )}
      <NewPage
        taken={Object.keys(pages)}
        onAdd={(key, title) => {
          onChange(t('add page'), (all) => ({ ...all, [key]: { title, blocks: [] } }))
          onOpen(key)
        }}
      />
    </>
  )
}
