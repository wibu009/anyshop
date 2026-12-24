import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { ownedByShop } from '../events'
import { AskAi } from '../ask-ai'
import { EventsPanel } from '../events-panel'
import { FieldInputs } from '../field-input'
import { LookChoices } from '../looks'
import { surprise } from '../../../shop/palette'
import { PaletteMaker } from '../palette-maker'
import { PagesPanel } from '../pages-panel'
import { blocksOf, complete, type Design, type DesignFields, type Media } from '../types'
import { useDraftActivity } from '../use-draft-activity'
import { useHistory } from '../use-history'
import type { ProductType } from '../../catalog/types'
import type { Change, Configuration, Draft, Item, Preset } from '../../configuration/types'
import { api, ApiError } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { readStored, session, store } from '../../../shared/lib/storage'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

/** What belongs to the shop and not to a look. */
const keepLogo = (now: Item, next: Item): Item => ({
  ...next,
  ...Object.fromEntries(ownedByShop.flatMap((key) => (now[key] === undefined ? [] : [[key, now[key]]]))),
})

const widths = { Phone: 390, Tablet: 820, Computer: 1280 }
const deviceNames = { Phone: t('Phone'), Tablet: t('Tablet'), Computer: t('Computer') }
const same = (a: unknown, b: unknown) => JSON.stringify(a) === JSON.stringify(b)

function designOf(sections: Configuration['sections'], changes: Change[] = []): Design {
  const theme = changes.find((c) => c.section === 'theme')
  const pages = { ...sections.pages }
  for (const change of changes.filter((c) => c.section === 'pages')) {
    if (change.value) pages[change.key] = change.value
    else delete pages[change.key]
  }
  const events = { ...sections.events }
  for (const change of changes.filter((c) => c.section === 'events')) {
    if (change.value) events[change.key] = change.value
    else delete events[change.key]
  }
  return { theme: theme ? (theme.value ?? {}) : (sections.theme?.theme ?? {}), pages, events }
}

/** What has to go into a draft so that the published design becomes this one. */
function changesTo(design: Design, published: Design): Change[] {
  const itemsOf = (section: 'pages' | 'events') =>
    [...new Set([...Object.keys(design[section]), ...Object.keys(published[section])])]
      .filter((key) => !same(design[section][key], published[section][key]))
      .map((key) => ({ section, key, value: design[section][key] ?? null }))
  return [...(same(design.theme, published.theme) ? [] : [{ section: 'theme', key: 'theme', value: design.theme }]), ...itemsOf('pages'), ...itemsOf('events')]
}

/** Work that waits in the browser, and the revision of the draft it began with. */
interface Unsaved {
  design: Design
  revision?: number
}

/** Asking the AI opens the new draft, and the same tab should be open there. */
const askingKey = 'anyshop.design.asking'

/** The start page of an event is edited like every other page. Real pages have no colon in their key. */
const eventPage = 'event:'

function withEventPages({ pages, events }: Design): Record<string, Item> {
  const homes = Object.entries(events).flatMap(([key, e]) => (e.home ? [[eventPage + key, { ...(e.home as Item), title: t('Start page: {name}', { name: String(e.name) }) }]] : []))
  return { ...pages, ...Object.fromEntries(homes) }
}

function withoutEventPages(design: Design, all: Record<string, Item>): Design {
  const isEvent = (key: string) => key.startsWith(eventPage)
  const events = Object.fromEntries(
    Object.entries(design.events).map(([key, e]) => {
      const page = all[eventPage + key]
      return [key, page ? { ...e, home: { ...page, title: (e.home as Item).title } } : e]
    }),
  )
  return { ...design, events, pages: Object.fromEntries(Object.entries(all).filter(([key]) => !isEvent(key))) }
}

/** The real web shop in a frame. It gets the design by message, so nothing has to be saved to see it. */
function Preview(props: { draft: unknown; path: string; width: number; selected?: number; onSelect: (block: number, page: string) => void; onMove: (page: string, block: number, item: number, change: Item) => void }) {
  const { draft, path, width, selected, onSelect, onMove } = props
  const frame = useRef<HTMLIFrameElement>(null)
  const box = useRef<HTMLDivElement>(null)
  const [space, setSpace] = useState(800)
  const [isReady, setIsReady] = useState(false)
  const send = useCallback((message: object) => frame.current?.contentWindow?.postMessage(message, window.location.origin), [])
  useEffect(() => {
    const receive = (e: MessageEvent<{ type?: string; block?: number; path?: string; item?: number; change?: Item }>) => {
      if (e.source !== frame.current?.contentWindow || e.origin !== window.location.origin) return
      if (e.data.type === 'ready') setIsReady(true)
      const { type, block, item, change } = e.data
      if (block === undefined) return
      const page = e.data.path === '/' ? 'home' : (e.data.path ?? '').slice(1)
      if (type === 'select-block') onSelect(block, page)
      if (type === 'move-item' && item !== undefined && change) onMove(page, block, item, change)
    }
    window.addEventListener('message', receive)
    return () => window.removeEventListener('message', receive)
  }, [onSelect, onMove])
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
      <iframe ref={frame} title={t('Preview of the web shop')} src="/?preview=1" style={{ width, height: `${100 / scale}%`, transform: `scale(${scale})` }} />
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
  const [draftError, setDraftError] = useState<unknown>()
  const [isRestored, setIsRestored] = useState(false)
  const { now: design, canUndo, canRedo, start, change, undo, redo } = useHistory<Design>()
  // The blocks may be in another order then, so none stays open.
  const step = useCallback((go: () => void) => (setSelected(undefined), go()), [])
  const [tab, setTab] = useState<'look' | 'pages' | 'events' | 'ask'>(() => (readStored<boolean>(session, askingKey) ? 'ask' : 'look'))
  // Somebody else changed the draft, while there is work here that is not saved.
  const [newer, setNewer] = useState<Draft>()
  const { activity, reload: reloadActivity } = useDraftActivity(draft?.status === 'Open' ? draft.id : undefined)
  const [pageKey, setPageKey] = useState('home')
  const [eventKey, setEventKey] = useState<string>()
  const [showsProducts, setShowsProducts] = useState(false)
  const [selected, setSelected] = useState<number>()
  const [device, setDevice] = useState<keyof typeof widths>('Computer')
  const { busy, error, run } = useAction()
  // Also while "Ask AI" saves, so the own new revision is not taken for one of somebody else.
  const [isSaving, setIsSaving] = useState(false)

  const storeKey = `anyshop.design.${draftId ?? 'new'}`
  const sections = configuration.data?.sections
  const published = useMemo(() => sections && designOf(sections), [sections])
  useEffect(() => {
    if (!sections) return
    // Work that was not saved, for example because someone opened another page or the session ended.
    const stored = readStored<Unsaved | Design>(session, storeKey)
    const work: Unsaved | undefined = stored && !('design' in stored) ? { design: stored } : stored
    /** Gives whether there is work that is not saved. */
    const begin = (saved: Design) => {
      // Work from before there were events.
      const unsaved = work && { ...work.design, events: work.design.events ?? saved.events }
      const isUnsaved = unsaved !== undefined && !same(unsaved, saved)
      setIsRestored(isUnsaved)
      start(isUnsaved ? unsaved : saved)
      return isUnsaved
    }
    if (!draftId) return void begin(designOf(sections))
    api.get<Draft>(`/configuration/drafts/${draftId}`).then((loaded) => {
      const isUnsaved = loaded.status === 'Open' && begin(designOf(sections, loaded.changes))
      // The work began with this revision. If there is a newer one, the person chooses, and saving never overwrites it.
      setDraft(isUnsaved ? { ...loaded, revision: work?.revision ?? loaded.revision } : loaded)
    }, setDraftError)
  }, [sections, draftId, storeKey, start])

  const changes = design && published ? changesTo(design, published) : []
  const saved = published && designOf(sections!, draft?.changes)
  const isChanged = Boolean(design && saved && !same(design, saved))
  const revision = draft?.revision
  useEffect(() => {
    if (design) store(session, storeKey, isChanged ? { design, revision } : undefined)
  }, [design, isChanged, revision, storeKey])
  useEffect(() => store(session, askingKey, undefined), [])
  // The AI, or another person, saved a new revision. Without own work it shows up at once, as a step that can be undone.
  const isBehind = draft !== undefined && activity !== undefined && activity.revision > draft.revision
  const adopt = useCallback(
    (next: Draft) => {
      setNewer(undefined)
      setDraft(next)
      if (sections && next.status === 'Open') step(() => change(`revision ${next.revision}`, () => designOf(sections, next.changes)))
    },
    [sections, change, step],
  )
  useEffect(() => {
    if (!isBehind || busy || isSaving) return
    let current = true
    api.get<Draft>(`/configuration/drafts/${draft.id}`).then(
      (next) => {
        if (current) (isChanged ? setNewer : adopt)(next)
      },
      () => undefined,
    )
    return () => {
      current = false
    }
  }, [isBehind, busy, isSaving, draft?.id, activity?.revision, isChanged, adopt])
  // Undoing "Add page" removes the page that is open.
  const isPageGone = design !== undefined && pageKey !== 'home' && !withEventPages(design)[pageKey]
  if (isPageGone) setPageKey('home')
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
      step(e.shiftKey ? redo : undo)
    }
    window.addEventListener('keydown', keys)
    return () => window.removeEventListener('keydown', keys)
  }, [step, undo, redo])

  // While an event is shown, the start page in the preview can be the one of the event.
  const isOnPage = tab === 'pages' || tab === 'ask'
  const openEvent = tab === 'events' ? eventKey : isOnPage && pageKey.startsWith(eventPage) ? pageKey.slice(eventPage.length) : undefined
  const shown = useMemo(() => {
    if (!design || !fields.data) return undefined
    // An event that somebody edits is shown as if it were going on.
    const shownEvent = design.events[openEvent ?? '']
    const seen: Record<string, Item> = shownEvent?.home ? { ...design.pages, home: shownEvent.home as Item } : design.pages
    const pages = Object.entries(seen).map(([key, page]) => ({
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
    const theme = complete(fields.data.theme, { ...design.theme, ...(shownEvent?.theme as Item | undefined) })
    return {
      pages,
      front: {
        theme,
        hasSale: ((shownEvent?.prices as Item[] | undefined)?.length ?? 0) > 0,
        eventEndsAt: shownEvent ? String(shownEvent.to) : null,
        logoText: media.data?.find((m) => m.id === theme.logo)?.description ?? null,
        pages: pages
          .map(({ key, page }) => ({ key, ...(page as Item) }) as unknown as { key: string; position: number; title: string })
          .sort((a, b) => a.position - b.position || a.title.localeCompare(b.title)),
      },
    }
  }, [design, fields.data, media.data, openEvent])

  if (draft && draft.status !== 'Open') {
    return (
      <>
        <h1>{t('Design')}</h1>
        <p className="warning">
          {t('This draft is {status}, so it cannot change any more. {link}.', { status: say(draft.status).toLowerCase(), link: <a href="#/design">{t('Start from the published design')}</a> })}
        </p>
      </>
    )
  }

  const loadError = configuration.error ?? fields.error ?? presets.error ?? types.error ?? media.error
  if (!design || !fields.data || !presets.data || !types.data || !shown) return <ErrorBox error={draftError ?? loadError} />

  const pageOf = (page: string) => (page === 'home' && openEvent && design.events[openEvent]?.home ? eventPage + openEvent : page)

  const saveDraft = async (draft?: Draft) => {
    const others = draft?.changes.filter((c) => !['theme', 'pages', 'events'].includes(c.section)) ?? []
    const body = { title: draft?.title ?? t('New design of the web shop'), changes: [...others, ...changes] }
    setIsSaving(true)
    try {
      const next = draft
        ? await api.put<Draft>(`/configuration/drafts/${draft.id}`, { ...body, revision: draft.revision })
        : await api.post<Draft>('/configuration/drafts', body)
      store(session, storeKey, undefined)
      setNewer(undefined)
      setDraft(next)
      return next
    } finally {
      setIsSaving(false)
    }
  }
  const save = (draft?: Draft) =>
    run(async () => {
      window.location.hash = `#/configuration/drafts/${(await saveDraft(draft)).id}`
    })

  return (
    <div className="designer">
      <div className="designer-bar">
        <h1>{t('Design')}</h1>
        <div className="options" role="group" aria-label={t('Size of the preview')}>
          {(Object.keys(widths) as (keyof typeof widths)[]).map((name) => (
            <button key={name} type="button" className="secondary" aria-pressed={device === name} onClick={() => setDevice(name)}>
              {deviceNames[name]}
            </button>
          ))}
        </div>
        <button type="button" className="secondary" disabled={!canUndo} onClick={() => step(undo)}>
          {t('Undo')}
        </button>
        <button type="button" className="secondary" disabled={!canRedo} onClick={() => step(redo)}>
          {t('Redo')}
        </button>
        <button type="button" disabled={busy || (draft ? !isChanged : changes.length === 0)} onClick={() => void save(draft)}>
          {t('Save as draft')}
        </button>
      </div>
      <div className="designer-notes">
        <ErrorBox error={error ?? loadError} />
        {draft && error instanceof ApiError && error.status === 409 && (
          <button type="button" className="secondary" disabled={busy} onClick={() => void save()}>
            {t('Save my work as a new draft')}
          </button>
        )}
        {draft?.isOutdated && <p className="warning">{t('The shop published something else since this draft began. You can go on here, and move the draft to the current version later.')}</p>}
        {newer && draft && newer.revision > draft.revision && isChanged && (
          <p className="warning">
            {t('{name} changed this draft, and your own work is not saved.', { name: newer.updatedBy.name })}{' '}
            <button type="button" className="secondary" onClick={() => adopt(newer)}>
              {t('Show the new one')}
            </button>{' '}{t('You can go back to yours with “Undo”.')}
          </p>
        )}
        {isRestored && isChanged && saved && (
          <p className="warning">
            {t('This is your work from before, which was not saved.')}{' '}
            <button type="button" className="secondary" onClick={() => (setIsRestored(false), step(() => start(saved)))}>
              {t('Throw it away')}
            </button>
          </p>
        )}
      </div>
      <aside className="designer-panel">
        <div className="tabs" role="group" aria-label={t('What to design')}>
          <button type="button" className="secondary" aria-pressed={tab === 'look'} onClick={() => setTab('look')}>
            {t('Look')}
          </button>
          <button type="button" className="secondary" aria-pressed={tab === 'pages'} onClick={() => (setTab('pages'), setShowsProducts(false))}>
            {t('Pages')}
          </button>
          <button type="button" className="secondary" aria-pressed={tab === 'events'} onClick={() => (setTab('events'), setShowsProducts(false))}>
            {t('Events')}
          </button>
          <button type="button" className="secondary" aria-pressed={tab === 'ask'} onClick={() => (setTab('ask'), setShowsProducts(false))}>
            {t('Ask AI')}
          </button>
        </div>
        {tab === 'ask' && (
          <AskAi
            draftId={draft?.id}
            page={pageKey}
            pageName={String(withEventPages(design)[pageKey]?.title ?? t('Start page'))}
            wishes={activity?.wishes ?? []}
            onSave={async () => (draft && !isChanged ? draft.id : (await saveDraft(draft)).id)}
            onAsked={(id) => {
              if (id === draftId) return void reloadActivity()
              store(session, askingKey, true)
              window.location.hash = `#/design/${id}`
            }}
          />
        )}
        {tab === 'events' && (
          <EventsPanel
            fields={fields.data}
            types={types.data}
            presets={presets.data}
            events={design.events}
            theme={design.theme}
            home={design.pages.home}
            selected={eventKey}
            onSelect={setEventKey}
            onChange={(what, edit) => change(what, (d) => ({ ...d, events: edit(d.events) }))}
            onEditHome={(key) => {
              setTab('pages')
              setSelected(undefined)
              setPageKey(eventPage + key)
            }}
          />
        )}
        {tab === 'look' && (
          <>
            <div className="panel-title">
              <h2>{t('Ready looks')}</h2>
              <button
                type="button"
                className="secondary"
                title={t('A ready look with new colors. Click until you like it, or undo.')}
                onClick={() => {
                  const looks = presets.data!.flatMap((p) => (p.kind === 'Look' && p.theme ? [p.theme] : []))
                  change(`surprise ${Date.now()}`, (d) => ({ ...d, theme: keepLogo(d.theme, surprise(looks)) }))
                }}
              >
                {t('Surprise me')}
              </button>
            </div>
            <LookChoices presets={presets.data} fields={fields.data.theme} onChoose={(theme) => change('look', (d) => ({ ...d, theme: keepLogo(d.theme, theme) }))} />
            <h2>{t('Your own')}</h2>
            <PaletteMaker accent={String(design.theme.accent ?? '#1d4d4f')} onChoose={(colors) => change('palette', (d) => ({ ...d, theme: { ...d.theme, ...colors } }))} />
            <label className="inline-check">
              <input type="checkbox" checked={showsProducts} onChange={(e) => setShowsProducts(e.target.checked)} />{' '}{t('Show the product list in the preview')}
            </label>
            <FieldInputs
              fields={fields.data.theme}
              value={design.theme}
              types={types.data}
              onChange={(key, value) => change(`theme ${key}`, (d) => ({ ...d, theme: { ...d.theme, [key]: value } }))}
            />
          </>
        )}
        {tab === 'pages' && (
          <PagesPanel
            fields={fields.data}
            types={types.data}
            pages={withEventPages(design)}
            pageKey={pageKey}
            presets={presets.data}
            selected={selected}
            onSelect={setSelected}
            onOpen={(key) => {
              setPageKey(key)
              setSelected(undefined)
            }}
            onChange={(what, edit) => change(what, (d) => withoutEventPages(d, edit(withEventPages(d))))}
          />
        )}
      </aside>
      <Preview
        draft={shown}
        path={showsProducts ? '/products?preview=1' : `/${!isOnPage || pageKey === 'home' || pageKey.startsWith(eventPage) ? '' : pageKey}?preview=1`}
        width={widths[device]}
        selected={tab === 'pages' ? selected : undefined}
        onMove={(shownPage, block, item, moved) => {
          const page = pageOf(shownPage)
          change(`${page} ${block} ${item} move`, (d) => {
            const all = withEventPages(d)
            const old = all[page]
            if (!old) return d
            const blocks = blocksOf(old).map((b, i) => (i === block ? { ...b, items: (b.items as Item[]).map((x, j) => (j === item ? { ...x, ...moved } : x)) } : b))
            return withoutEventPages(d, { ...all, [page]: { ...old, blocks } })
          })
        }}
        onSelect={(block, shownPage) => {
          // Links work in the preview, so it may show another page than the one that is open here.
          const page = pageOf(shownPage)
          if (page !== 'home' && !withEventPages(design)[page]) return
          setTab('pages')
          setShowsProducts(false)
          setPageKey(page)
          setSelected(block)
        }}
      />
    </div>
  )
}
