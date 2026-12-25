import { NotFound } from './not-found'
import { BlockView } from '../blocks/block-view'
import { isOver } from '../blocks/countdown'
import { useShop } from '../shop-context'
import type { Block, FrontPage } from '../types'
import { ApiError } from '../../shared/api/client'
import { useLoad } from '../../shared/hooks/use-load'
import { useTitle } from '../use-title'
import { shopName } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'

export function Blocks({ page }: { page: FrontPage }) {
  const { front } = useShop()
  const shown = page.page.blocks.flatMap((block, index) => (isOver(block, front.eventEndsAt) ? [] : [{ block, index }]))
  return shown.map(({ block, index }, i) => <BlockView key={`${block.type}-${index}`} block={block} images={page.images} index={index} isFirst={i === 0} />)
}

function PublishedPage({ pageKey }: { pageKey: string }) {
  const { data, error } = useLoad<FrontPage>(`/web-shop/pages/${encodeURIComponent(pageKey)}`)
  useTitle(pageKey === 'home' ? undefined : data?.page.title, data?.page.description)
  if (error instanceof ApiError && error.status === 404) return pageKey === 'home' ? <PlainHome /> : <NotFound />
  if (error) return <p className="notice">{t('The page could not be loaded. Check your connection and try again.')}</p>
  return data ? <Blocks page={data} /> : <div className="loading" aria-busy="true" />
}

const standard = { background: 'none', space: 'normal', width: 'normal' }

/** A shop that has not designed a start page yet still shows its name and its products. */
function PlainHome() {
  const { kinds, categories } = useShop()
  useTitle()
  const blocks: Block[] = [
    { ...standard, type: 'hero', eyebrow: '', title: shopName(), text: '', button: t('See all products'), link: '/products', layout: 'type', height: 'normal' },
    { ...standard, type: 'products', title: t('New'), kind: '', sort: 'newest', count: 12, layout: 'theme', button: '' },
    ...(categories.length > 1
      ? [{ ...standard, type: 'kinds', show: 'categories', title: t('What are you looking for?'), layout: 'chips', items: [] }]
      : kinds.length > 1
      ? [{ ...standard, type: 'kinds', title: t('What are you looking for?'), layout: 'chips', items: kinds.map((k) => ({ kind: k.key, label: k.name })) }]
      : []),
  ]
  return <Blocks page={{ key: 'home', page: { title: shopName(), description: '', blocks }, images: [] }} />
}

export function ContentPage({ pageKey }: { pageKey: string }) {
  const { draftPages, front } = useShop()
  // With an event, the start page can be another one.
  if (!draftPages) return <PublishedPage key={`${pageKey} ${front.eventEndsAt}`} pageKey={pageKey} />
  const draft = draftPages.find((p) => p.key === pageKey)
  return draft ? <Blocks page={draft} /> : pageKey === 'home' ? <PlainHome /> : <NotFound />
}
