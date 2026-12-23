import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { FieldInputs } from '../field-input'
import { LookChoices } from '../looks'
import { PagesPanel } from '../pages-panel'
import { blocksOf, complete, type Design, type DesignFields, type Media } from '../types'
import { useHistory } from '../use-history'
import type { ProductType } from '../../catalog/types'
import type { Change, Configuration, Draft, Item, Preset } from '../../configuration/types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'

const widths = { Phone: 390, Tablet: 820, Computer: 1280 }
const same = (a: unknown, b: unknown) => JSON.stringify(a) === JSON.stringify(b)

function designOf(sections: Configuration['sections'], changes: Change[] = []): Design {
  const theme = changes.find((c) => c.section === 'theme')
  const pages = { ...sections.pages }
  for (const change of changes.filter((c) => c.section === 'pages')) {
    if (change.value) pages[change.key] = change.value
    else delete pages[change.key]
  }
  return { theme: theme ? (theme.value ?? {}) : (sections.theme?.theme ?? {}), pages }
}

/** What has to go into a draft so that the published design becomes this one. */
function changesTo(design: Design, published: Design): Change[] {
  const keys = new Set([...Object.keys(design.pages), ...Object.keys(published.pages)])
  return [
    ...(same(design.theme, published.theme) ? [] : [{ section: 'theme', key: 'theme', value: design.theme }]),
    ...[...keys]
      .filter((key) => !same(design.pages[key], published.pages[key]))
      .map((key) => ({ section: 'pages', key, value: design.pages[key] ?? null })),
  ]
}

/** The real web shop in a frame. It gets the design by message, so nothing has to be saved to see it. */
function Preview(props: { draft: unknown; path: string; width: number; selected?: number; onSelect: (block: number) => void }) {
  const { draft, path, width, selected, onSelect } = props
  const frame = useRef<HTMLIFrameElement>(null)
  const box = useRef<HTMLDivElement>(null)
  const [space, setSpace] = useState(800)
  const [isReady, setIsReady] = useState(false)
  const send = useCallback((message: object) => frame.current?.contentWindow?.postMessage(message, window.location.origin), [])
  useEffect(() => {
    const receive = (e: MessageEvent<{ type?: string; block?: number }>) => {
      if (e.source !== frame.current?.contentWindow || e.origin !== window.location.origin) return
      if (e.data.type === 'ready') setIsReady(true)
      if (e.data.type === 'select-block' && e.data.block !== undefined) onSelect(e.data.block)
    }
    window.addEventListener('message', receive)
    return () => window.removeEventListener('message', receive)
  }, [onSelect])
  useEffect(() => {
    const observer = new ResizeObserver(([entry]) => setSpace(entry!.contentRect.width))
    observer.observe(box.current!)
    return () => observer.disconnect()
  }, [])
  useEffect(() => {
    if (isReady) send({ type: 'draft', draft })
  }, [isReady, draft, send])
  useEffect(() => {
    if (isReady) send({ type: 'go', path })
  }, [isReady, path, send])
  useEffect(() => {
    if (isReady && selected !== undefined) send({ type: 'show-block', block: selected })
  }, [isReady, selected, send])
  // A wide screen is shown smaller, so a small window also shows how it looks on a computer.
  const scale = Math.min(1, space / width)
  return (
    <div className="preview-box" ref={box}>
      <iframe ref={frame} title="Preview of the web shop" src="/?preview=1" style={{ width, height: `${100 / scale}%`, transform: `scale(${scale})` }} />
    </div>
  )
}

export function DesignPage({ draftId }: { draftId?: string }) {
  const configuration = useLoad<Configuration>('/configuration')
  const fields = useLoad<DesignFields>('/design/fields')
  const presets = useLoad<Preset[]>('/configuration/presets')
  const types = useLoad<ProductType[]>('/product-types')
  const media = useLoad<Media[]>('/media')
  const [draft, setDraft] = useState<Draft>()
  const { now: design, canUndo, canRedo, start, change, undo, redo } = useHistory<Design>()
  const [tab, setTab] = useState<'look' | 'pages'>('look')
  const [pageKey, setPageKey] = useState('home')
  const [showsProducts, setShowsProducts] = useState(false)
  const [selected, setSelected] = useState<number>()
  const [device, setDevice] = useState<keyof typeof widths>('Computer')
  const { busy, error, run } = useAction()

  const sections = configuration.data?.sections
  const published = useMemo(() => sections && designOf(sections), [sections])
  useEffect(() => {
    if (!sections) return
    if (!draftId) return start(designOf(sections))
    api.get<Draft>(`/configuration/drafts/${draftId}`).then(
      (loaded) => {
        setDraft(loaded)
        start(designOf(sections, loaded.changes))
      },
      () => start(designOf(sections)),
    )
  }, [sections, draftId, start])

  const changes = design && published ? changesTo(design, published) : []
  const saved = published && designOf(sections!, draft?.changes)
  const isChanged = Boolean(design && saved && !same(design, saved))
  useEffect(() => {
    if (!isChanged) return
    const warn = (e: BeforeUnloadEvent) => e.preventDefault()
    window.addEventListener('beforeunload', warn)
    return () => window.removeEventListener('beforeunload', warn)
  }, [isChanged])
  useEffect(() => {
    const keys = (e: KeyboardEvent) => {
      if (!(e.ctrlKey || e.metaKey) || e.key.toLowerCase() !== 'z' || (e.target as Element).matches('input:not([type=range], [type=color]), textarea')) return
      e.preventDefault()
      if (e.shiftKey) redo()
      else undo()
    }
    window.addEventListener('keydown', keys)
    return () => window.removeEventListener('keydown', keys)
  }, [undo, redo])

  const shown = useMemo(() => {
    if (!design || !fields.data) return undefined
    const pages = Object.entries(design.pages).map(([key, page]) => ({
      key,
      page: {
        ...complete(fields.data!.page, page),
        blocks: blocksOf(page).flatMap((block) => {
          const definition = fields.data!.blocks.find((b) => b.type === block.type)
          return definition ? [{ type: block.type, ...complete(definition.fields, block) }] : []
        }),
      },
      images: media.data ?? [],
    }))
    const theme = complete(fields.data.theme, design.theme)
    return {
      pages,
      front: {
        theme,
        logoText: media.data?.find((m) => m.id === theme.logo)?.description ?? null,
        pages: pages
          .map(({ key, page }) => ({ key, ...(page as Item) }) as unknown as { key: string; position: number; title: string })
          .sort((a, b) => a.position - b.position || a.title.localeCompare(b.title)),
      },
    }
  }, [design, fields.data, media.data])

  const loadError = configuration.error ?? fields.error ?? presets.error ?? types.error ?? media.error
  if (!design || !fields.data || !presets.data || !types.data || !shown) return <ErrorBox error={loadError} />

  const save = () =>
    run(async () => {
      const others = draft?.changes.filter((c) => c.section !== 'theme' && c.section !== 'pages') ?? []
      const body = { title: draft?.title ?? 'New design of the web shop', changes: [...others, ...changes] }
      const next = draft
        ? await api.put<Draft>(`/configuration/drafts/${draft.id}`, { ...body, revision: draft.revision })
        : await api.post<Draft>('/configuration/drafts', body)
      setDraft(next)
      window.location.hash = `#/configuration/drafts/${next.id}`
    })

  return (
    <div className="designer">
      <div className="designer-bar">
        <h1>Design</h1>
        <div className="options" role="group" aria-label="Size of the preview">
          {(Object.keys(widths) as (keyof typeof widths)[]).map((name) => (
            <button key={name} type="button" className="secondary" aria-pressed={device === name} onClick={() => setDevice(name)}>
              {name}
            </button>
          ))}
        </div>
        <button type="button" className="secondary" disabled={!canUndo} onClick={undo}>
          Undo
        </button>
        <button type="button" className="secondary" disabled={!canRedo} onClick={redo}>
          Redo
        </button>
        <button type="button" disabled={busy || changes.length === 0 || (Boolean(draft) && !isChanged)} onClick={() => void save()}>
          Save as draft
        </button>
      </div>
      <ErrorBox error={error ?? loadError} />
      <aside className="designer-panel">
        <div className="tabs" role="group" aria-label="What to design">
          <button type="button" className="secondary" aria-pressed={tab === 'look'} onClick={() => setTab('look')}>
            Look
          </button>
          <button type="button" className="secondary" aria-pressed={tab === 'pages'} onClick={() => (setTab('pages'), setShowsProducts(false))}>
            Pages
          </button>
        </div>
        {tab === 'look' ? (
          <>
            <h2>Ready looks</h2>
            <LookChoices presets={presets.data} fields={fields.data.theme} onChoose={(theme) => change('look', (d) => ({ ...d, theme: { ...theme, ...(d.theme.logo !== undefined && { logo: d.theme.logo }) } }))} />
            <h2>Your own</h2>
            <label className="inline-check">
              <input type="checkbox" checked={showsProducts} onChange={(e) => setShowsProducts(e.target.checked)} /> Show the product list in the preview
            </label>
            <FieldInputs
              fields={fields.data.theme}
              value={design.theme}
              types={types.data}
              onChange={(key, value) => change(`theme ${key}`, (d) => ({ ...d, theme: { ...d.theme, [key]: value } }))}
            />
          </>
        ) : (
          <PagesPanel
            fields={fields.data}
            types={types.data}
            pages={design.pages}
            pageKey={pageKey}
            selected={selected}
            onSelect={setSelected}
            onOpen={(key) => {
              setPageKey(key)
              setSelected(undefined)
            }}
            onChange={(what, edit) => change(what, (d) => ({ ...d, pages: edit(d.pages) }))}
          />
        )}
      </aside>
      <Preview
        draft={shown}
        path={showsProducts ? '/products?preview=1' : `/${pageKey === 'home' ? '' : pageKey}?preview=1`}
        width={widths[device]}
        selected={tab === 'pages' ? selected : undefined}
        onSelect={(block) => {
          if (showsProducts) return
          setTab('pages')
          setSelected(block)
        }}
      />
    </div>
  )
}
