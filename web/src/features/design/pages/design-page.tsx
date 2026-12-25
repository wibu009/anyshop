import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { ownedByShop } from '../events'
import { AskAi } from '../ask-ai'
import { EventsPanel } from '../events-panel'
import { FieldInputs } from '../field-input'
import { LookChoices } from '../looks'
import { surprise } from '../../../shop/palette'
import { plainHome } from '../../../shop/plain-home'
import { PaletteMaker } from '../palette-maker'
import { blockEdits, PagesPanel, type PagesView } from '../pages-panel'
import { PreviewFrame, type Device } from '../preview-frame'
import { blocksOf, complete, mostLetters, type Design, type DesignFields, type Media } from '../types'
import { useDraftActivity } from '../use-draft-activity'
import { useHistory } from '../use-history'
import type { ProductType } from '../../catalog/types'
import type { Change, Configuration, Draft, Item, Preset } from '../../configuration/types'
import { Sign } from '../../../admin/sign'
import { api, ApiError } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { readStored, session, store } from '../../../shared/lib/storage'
import { shopName } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'
import { useUnsavedWarning } from '../../../shared/hooks/use-unsaved-warning'

/** What belongs to the shop and not to a look. */
const keepLogo = (now: Item, next: Item): Item => ({
  ...next,
  ...Object.fromEntries(ownedByShop.flatMap((key) => (now[key] === undefined ? [] : [[key, now[key]]]))),
})

const devices: [Device, string, string][] = [['Phone', t('Phone'), 'phone'], ['Tablet', t('Tablet'), 'tablet'], ['Computer', t('Computer'), 'computer']]
const productList = ':products'

type Tab = 'pages' | 'look' | 'events' | 'ask'
const tabs: [Tab, string, string][] = [['look', t('Look'), 'brush'], ['pages', t('Pages'), 'layers'], ['events', t('Events'), 'calendar'], ['ask', t('Ask AI'), 'spark']]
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
  const [tab, setTab] = useState<Tab>(() => (readStored<boolean>(session, askingKey) ? 'ask' : 'look'))
  // Somebody else changed the draft, while there is work here that is not saved.
  const [newer, setNewer] = useState<Draft>()
  const { activity, reload: reloadActivity } = useDraftActivity(draft?.status === 'Open' ? draft.id : undefined)
  const [pageKey, setPageKey] = useState('home')
  const [eventKey, setEventKey] = useState<string>()
  const [showsProducts, setShowsProducts] = useState(false)
  const [selected, setSelected] = useState<number>()
  const [device, setDevice] = useState<Device>(() => (window.innerWidth < 832 ? 'Phone' : 'Computer'))
  const [view, setView] = useState<PagesView>()
  const [isFine, setIsFine] = useState(false)
  const { busy, error, run } = useAction()
  // Somebody writes on the page itself. The text is not here yet, but it is work that must not get lost.
  const [isWriting, setIsWriting] = useState(false)
  const [notice, setNotice] = useState<string>()
  const [wish, setWish] = useState<{ id: string; text: string }>(() => ({ id: crypto.randomUUID(), text: '' }))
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
    if (!isBehind || busy || isSaving || isWriting) return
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
  }, [isBehind, busy, isSaving, isWriting, draft?.id, activity?.revision, isChanged, adopt])
  // Undoing "Add page" removes the page that is open.
  const isPageGone = design !== undefined && pageKey !== 'home' && !withEventPages(design)[pageKey]
  if (isPageGone) setPageKey('home')
  useUnsavedWarning(isChanged)
  useEffect(() => {
    const keys = (e: KeyboardEvent) => {
      if (!(e.ctrlKey || e.metaKey) || e.key.toLowerCase() !== 'z' || (e.target as Element).matches('input:not([type=range], [type=color]), textarea')) return
      e.preventDefault()
      step(e.shiftKey ? redo : undo)
    }
    window.addEventListener('keydown', keys)
    return () => window.removeEventListener('keydown', keys)
  }, [step, undo, redo])

  const panel = useRef<HTMLElement>(null)
  useEffect(() => void panel.current?.scrollTo(0, 0), [tab, selected, view?.is, isFine])
  const plain = useMemo<Item>(() => ({ title: t('Home'), inMenu: false, blocks: plainHome((types.data?.length ?? 0) > 1 ? 'types' : undefined) }), [types.data])

  // While an event is shown, the start page in the preview can be the one of the event.
  const isOnPage = tab !== 'events'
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

  const names = useMemo(() => Object.fromEntries(fields.data?.blocks.map((b) => [b.type, say(b.name)]) ?? []), [fields.data])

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

  // Without a page of its own, visitors see a simple one. It is the first draft of the page as soon as somebody touches it.
  const allPages: Record<string, Item> = { ...(!design.pages.home && { home: plain }), ...withEventPages(design) }
  const changePages = (what: string, edit: (pages: Record<string, Item>) => Record<string, Item>) =>
    change(what, (d) => {
      const { home, ...others } = edit({ ...(!d.pages.home && { home: plain }), ...withEventPages(d) })
      return withoutEventPages(d, home && home !== plain ? { home, ...others } : others)
    })
  const select = (block: number | undefined) => {
    setSelected(block)
    setView(undefined)
  }
  const openPage = (key: string) => {
    setShowsProducts(key === productList)
    if (key !== productList) setPageKey(key)
    if (tab === 'events') setTab('pages')
    select(undefined)
  }
  const openTab = (next: Tab) => {
    setTab(next)
    if (next !== 'look') setShowsProducts(false)
  }

  return (
    <div className="studio">
      <header className="studio-bar">
        <a className="icon" href="#/home" aria-label={t('Leave the designer')} title={t('Leave the designer')}>
          <Sign name="back" />
        </a>
        <h1>{shopName()}</h1>
        <select className="page-choice" aria-label={t('Page')} value={showsProducts ? productList : pageKey} onChange={(e) => (e.target.value === ':new' ? (openTab('pages'), select(undefined), setView({ is: 'new' })) : openPage(e.target.value))}>
          {Object.entries(allPages)
            .sort(([a], [b]) => (a === 'home' ? -1 : b === 'home' ? 1 : a.localeCompare(b)))
            .map(([key, p]) => (
              <option key={key} value={key}>
                {p === plain ? t('Start page (not designed yet)') : String(p.title)}
              </option>
            ))}
          <option value={productList}>{t('List of products')}</option>
          <option value=":new">{t('New page…')}</option>
        </select>
        <div className="segments devices" role="group" aria-label={t('Size of the preview')}>
          {devices.map(([key, name, sign]) => (
            <button key={key} type="button" className="icon" aria-label={name} title={name} aria-pressed={device === key} onClick={() => setDevice(key)}>
              <Sign name={sign} />
            </button>
          ))}
        </div>
        <p className="muted" role="status" data-unsaved={isChanged || undefined} title={isChanged ? t('Not saved yet') : undefined}>
          {isChanged ? t('Not saved yet') : draft ? t('Saved in the draft') : t('As visitors see it')}
        </p>
        <button type="button" className="icon" aria-label={t('Undo')} title={t('Undo')} disabled={!canUndo} onClick={() => step(undo)}>
          <Sign name="undo" />
        </button>
        <button type="button" className="icon" aria-label={t('Redo')} title={t('Redo')} disabled={!canRedo} onClick={() => step(redo)}>
          <Sign name="redo" />
        </button>
        <button type="button" disabled={busy || (draft ? !isChanged : changes.length === 0)} onClick={() => void save(draft)}>
          {t('Save as draft')}
        </button>
      </header>
      <nav className="studio-rail" aria-label={t('What to design')}>
        {tabs.map(([key, name, sign]) => (
          <button key={key} type="button" aria-pressed={tab === key} onClick={() => openTab(key)}>
            <Sign name={sign} />
            {name}
          </button>
        ))}
      </nav>
      <aside className="studio-panel" ref={panel}>
        {tab === 'ask' && (
          <AskAi
            draftId={draft?.id}
            page={pageKey}
            pageName={String(allPages[pageKey]?.title ?? t('Start page'))}
            wishes={activity?.wishes ?? []}
            onSave={async () => (draft && !isChanged ? draft.id : (await saveDraft(draft)).id)}
            wish={wish}
            onWish={setWish}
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
              select(undefined)
              setPageKey(eventPage + key)
            }}
          />
        )}
        {tab === 'look' && (
          <>
            <div className="segments" role="group" aria-label={t('Look')}>
              <button type="button" aria-pressed={!isFine} onClick={() => setIsFine(false)}>
                {t('Ready looks')}
              </button>
              <button type="button" aria-pressed={isFine} onClick={() => setIsFine(true)}>
                {t('Every detail')}
              </button>
            </div>
            {isFine ? (
              <>
                <PaletteMaker accent={String(design.theme.accent ?? '#1d4d4f')} onChoose={(colors) => change('palette', (d) => ({ ...d, theme: { ...d.theme, ...colors } }))} />
                <FieldInputs
                  fields={fields.data.theme}
                  value={design.theme}
                  types={types.data}
                  onChange={(key, value) => change(`theme ${key}`, (d) => ({ ...d, theme: { ...d.theme, [key]: value } }))}
                />
              </>
            ) : (
              <>
                <button
                  type="button"
                  className="secondary surprise"
                  title={t('A ready look with new colors. Click until you like it, or undo.')}
                  onClick={() => {
                    const looks = presets.data!.flatMap((p) => (p.kind === 'Look' && p.theme ? [p.theme] : []))
                    change(`surprise ${Date.now()}`, (d) => ({ ...d, theme: keepLogo(d.theme, surprise(looks)) }))
                  }}
                >
                  <Sign name="spark" /> {t('Surprise me')}
                </button>
                <LookChoices presets={presets.data} fields={fields.data.theme} chosen={design.theme} onChoose={(theme) => change('look', (d) => ({ ...d, theme: keepLogo(d.theme, theme) }))} />
              </>
            )}
          </>
        )}
        {tab === 'pages' && <PagesPanel fields={fields.data} types={types.data} pages={allPages} pageKey={pageKey} presets={presets.data} selected={selected} view={view} device={device} onView={(next) => (setSelected(undefined), setView(next))} onSelect={select} onOpen={openPage} onChange={changePages} />}
      </aside>
      <div className="studio-notes">
        <ErrorBox error={error ?? loadError} />
        {notice && (
          <p className="warning" role="alert">
            {notice}
          </p>
        )}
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
      <PreviewFrame
        draft={shown}
        path={showsProducts ? '/products?preview=1' : `/${!isOnPage || pageKey === 'home' || pageKey.startsWith(eventPage) ? '' : pageKey}?preview=1`}
        device={device}
        names={names}
        isFull={blocksOf(allPages[pageOf(pageKey)] ?? {}).length >= fields.data.mostBlocks}
        selected={tab === 'pages' && !view ? selected : undefined}
        onEdit={(shownPage, edit) => {
          if (edit.type === 'editing') return setIsWriting(edit.is)
          if (edit.type === 'history') return step(edit.go === 'undo' ? undo : redo)
          // Links of the menu work in the preview, so it may show another page than the one that is open here.
          const page = pageOf(shownPage)
          const old = allPages[page]
          if (!old) return
          const { block } = edit
          setNotice(undefined)
          if (edit.type === 'move-item' || edit.type === 'edit-text') {
            let what = edit
            if (what.type === 'edit-text') {
              const { kind, field, value } = what
              if (blocksOf(old)[block]?.type !== kind) return setNotice(t('The page changed while you were writing, so your text was not saved: {text}', { text: value }))
              const most = mostLetters(fields.data!.blocks.find((d) => d.type === kind), field)
              if (value.length > most) setNotice(t('Only {most} letters fit here, so the rest was cut.', { most }))
              what = { ...what, value: value.slice(0, most) }
            }
            const done = what
            // The pieces of a block that nobody changed yet are only in its description.
            const itemsOf = (b: Item) => (b.items ?? fields.data!.blocks.find((d) => d.type === b.type)?.fields.find((f) => f.key === 'items')?.default ?? []) as Item[]
            const setItem = (b: Item, item: number, what: Item) => ({ ...b, items: itemsOf(b).map((x, j) => (j === item ? { ...x, ...what } : x)) })
            const next = (b: Item) => {
              if (done.type === 'move-item') return setItem(b, done.item, done.change)
              const [list, item, key] = done.field.split('.')
              return key ? setItem(b, Number(item), { [key]: done.value }) : { ...b, [list!]: done.value }
            }
            changePages(`${page} ${block} ${edit.type} ${edit.type === 'move-item' ? edit.item : `${edit.field} ${Date.now()}`}`, (all) => (all[page] ? { ...all, [page]: { ...all[page], blocks: blocksOf(all[page]).map((b, i) => (i === block ? next(b) : b)) } } : all))
            return
          }
          setTab('pages')
          setShowsProducts(false)
          setPageKey(page)
          if (edit.type === 'select-block') return select(block)
          const edits = blockEdits(changePages, page, select)
          if (edit.action === 'add') {
            setSelected(undefined)
            setView({ is: 'add', at: block })
          }
          if (edit.action === 'up') edits.move(block, block - 1)
          if (edit.action === 'down') edits.move(block, block + 1)
          if (edit.action === 'copy') edits.copy(block)
          if (edit.action === 'remove') edits.remove(block)
        }}
      />
    </div>
  )
}
