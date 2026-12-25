import { useState, type CSSProperties, type ReactNode } from 'react'
import { Collage } from './collage'
import { Compare } from './compare'
import { Clock, useSecondsUntil } from './countdown'
import { GiantWord } from './giant-word'
import { Spots } from './spots'
import { Icon } from '../components/icon'
import { Picture, ProductPicture, imageUrl } from '../components/picture'
import { GridSkeleton, ProductGrid } from '../components/product-grid'
import { RichText } from '../components/rich-text'
import { lettersOn } from '../color'
import { rememberProduct } from '../known-products'
import { Link } from '../router'
import { useShop } from '../shop-context'
import { editable } from '../preview'
import { prepareTransition } from '../transition'
import type { Block, BlockItem, PageImage, ProductList } from '../types'
import { useLoad } from '../../shared/hooks/use-load'
import { t } from '../../shared/i18n/t'

interface Props {
  block: Block
  /** What a picture shows, for people who cannot see it. */
  describe: (id: unknown) => string
  /** The first block of a page has its main heading. */
  isFirst: boolean
}

const text = (block: Block, field: string) => String(block[field] ?? '')

function Title({ block, isFirst }: { block: Block; isFirst: boolean }) {
  const title = text(block, 'title')
  if (!title) return null
  const Heading = isFirst ? 'h1' : 'h2'
  return (
    <Heading>
      <span {...editable('title')}>{title}</span>
    </Heading>
  )
}

function ButtonLink({ label, href, second, field = 'button' }: { label: string; href: string; second?: boolean; field?: string }) {
  if (!label) return null
  return (
    <Link className={second ? 'button second' : 'button'} href={href || '/products'} {...editable(field)}>
      {label}
    </Link>
  )
}

/** Real products instead of a picture, spread like cards in a hand. */
function Fan({ kind }: { kind: string }) {
  const { data } = useLoad<ProductList>(`/web-shop/products?sort=Newest&size=5&inStock=true${kind && `&kind=${encodeURIComponent(kind)}`}`)
  const products = data?.products ?? []
  // Three or five look right. Fewer would look like a mistake.
  const shown = products.length >= 5 ? products : products.length >= 3 ? products.slice(0, 3) : []
  if (data && shown.length === 0) return null
  const middle = (shown.length - 1) / 2
  return (
    <ul className="fan" data-count={shown.length} aria-label={t('New in the shop')}>
      {shown.map((product, i) => (
        <li key={product.slug} style={{ '--place': i - middle, '--far': Math.abs(i - middle) } as React.CSSProperties}>
          <Link
            href={`/product/${product.slug}`}
            aria-label={product.name}
            onClick={(e) => {
              rememberProduct(product)
              prepareTransition(e.currentTarget.querySelector('.picture'))
            }}
          >
            <ProductPicture id={product.imageIds[0]} name={product.name} isMain />
          </Link>
        </li>
      ))}
    </ul>
  )
}

function Hero({ block, describe, isFirst }: Props) {
  const Heading = isFirst ? 'h1' : 'h2'
  const showsProducts = !block.image && block.showProducts !== false && block.layout !== 'type'
  return (
    <div className="hero" data-layout={text(block, 'layout')} data-height={text(block, 'height')} data-image={Boolean(block.image)} data-products={showsProducts}>
      <div className="hero-text">
        {text(block, 'eyebrow') && <p className="eyebrow" {...editable('eyebrow')}>{text(block, 'eyebrow')}</p>}
        <Heading>
          <span {...editable('title')}>{text(block, 'title')}</span>
        </Heading>
        {text(block, 'text') && <p className="lead" {...editable('text')}>{text(block, 'text')}</p>}
        <div className="actions">
          <ButtonLink label={text(block, 'button')} href={text(block, 'link')} />
          <ButtonLink label={text(block, 'button2')} href={text(block, 'link2')} second field="button2" />
        </div>
      </div>
      {block.layout !== 'type' && <Picture id={block.image} text={describe(block.image)} />}
      {showsProducts && <Fan kind={text(block, 'kind')} />}
    </div>
  )
}

function Products({ block, isFirst }: Props) {
  const { front } = useShop()
  const kind = text(block, 'kind')
  const sort = { newest: 'Newest', cheapest: 'Cheapest', name: 'Name' }[text(block, 'sort')] ?? 'Newest'
  const query = new URLSearchParams({ sort, size: String(block.count), ...(kind && { kind }), ...(block.onlyInStock === true && { inStock: 'true' }), ...(block.onlyOnSale === true && { onSale: 'true' }) })
  const { data } = useLoad<ProductList>(`/web-shop/products?${query}`)
  const layout = block.layout === 'theme' ? String(front.theme.productList) : text(block, 'layout')
  // A block without products would only show a title, so it stays away.
  if (data?.products.length === 0) return null
  return (
    <>
      <div className="title-row">
        <Title block={block} isFirst={isFirst} />
        {text(block, 'button') && (
          <Link className="more" href={kind ? `/products?kind=${kind}` : '/products'} {...editable('button')}>
            {text(block, 'button')}
          </Link>
        )}
      </div>
      {data ? <ProductGrid products={data.products} layout={layout} /> : <GridSkeleton count={Math.min(Number(block.count), 5)} layout={layout} />}
    </>
  )
}

/** A look into the shelf behind a tile that has no picture of its own. */
function Peek({ of }: { of: string }) {
  const { data } = useLoad<ProductList>(`/web-shop/products?size=3&${of}`)
  return (
    <span className="peek" aria-hidden="true">
      {data?.products.map((product) => <ProductPicture key={product.slug} id={product.imageIds[0]} name={product.name} />)}
    </span>
  )
}

/** The categories that are in no other one. */
function Shelves({ block, isFirst }: Omit<Props, 'describe'>) {
  const { categories } = useShop()
  const layout = text(block, 'layout')
  return (
    <>
      <Title block={block} isFirst={isFirst} />
      <ul className="kinds" data-layout={layout}>
        {categories
          .filter((c) => c.parent === null)
          .map((c) => (
            <li key={c.slug}>
              <Link href={`/products?category=${c.slug}`}>
                {layout !== 'chips' && <Peek of={`category=${encodeURIComponent(c.slug)}`} />}
                <span className="kind-name">{c.name}</span>
              </Link>
            </li>
          ))}
      </ul>
    </>
  )
}

function Kinds({ block, describe, isFirst }: Props) {
  const { kinds, categories } = useShop()
  if (text(block, 'show') === 'categories' && categories.length > 0) return <Shelves block={block} isFirst={isFirst} />
  const items: BlockItem[] = block.items?.length ? block.items : kinds.map((k) => ({ kind: k.key }))
  return (
    <>
      <Title block={block} isFirst={isFirst} />
      <ul className="kinds" data-layout={text(block, 'layout')}>
        {items.map((item, i) => (
          <li key={i}>
            <Link href={item.kind ? `/products?kind=${item.kind}` : '/products'}>
              {item.image || !['tiles', 'list'].includes(text(block, 'layout')) ? <Picture id={item.image} text={describe(item.image)} /> : <Peek of={item.kind ? `kind=${encodeURIComponent(item.kind)}` : ''} />}
              <span className="kind-name">{item.label || kinds.find((k) => k.key === item.kind)?.name || t('All products')}</span>
            </Link>
          </li>
        ))}
      </ul>
    </>
  )
}

function Gallery({ block, describe, isFirst }: Props) {
  return (
    <>
      <Title block={block} isFirst={isFirst} />
      <div className="gallery" data-layout={text(block, 'layout')} style={{ '--gallery-columns': Number(block.columns) } as React.CSSProperties}>
        {(block.items ?? [])
          .filter((item) => item.image)
          .map((item, i) => {
            const picture = (
              <>
                <Picture id={item.image} text={item.caption || describe(item.image)} />
                {item.caption && <figcaption>{item.caption}</figcaption>}
              </>
            )
            return <figure key={i}>{item.link ? <Link href={item.link}>{picture}</Link> : picture}</figure>
          })}
      </div>
    </>
  )
}

function Points({ block, isFirst }: Props) {
  return (
    <>
      <Title block={block} isFirst={isFirst} />
      <ul className="points" data-layout={text(block, 'layout')}>
        {(block.items ?? []).map((item, i) => (
          <li key={i}>
            {item.icon === 'none' ? <span className="number">{i + 1}</span> : <Icon name={item.icon ?? 'check'} />}
            <div>
              <h3 {...editable(`items.${i}.title`)}>{item.title}</h3>
              <RichText text={item.text ?? ''} />
            </div>
          </li>
        ))}
      </ul>
    </>
  )
}

function Quotes({ block, describe, isFirst }: Props) {
  return (
    <>
      <Title block={block} isFirst={isFirst} />
      <div className="quotes" data-layout={text(block, 'layout')}>
        {(block.items ?? []).map((item, i) => (
          <figure key={i}>
            <blockquote>{item.text}</blockquote>
            <figcaption>
              <Picture id={item.image} text={describe(item.image)} />
              <span>
                <strong>{item.name}</strong>
                {item.detail && <small>{item.detail}</small>}
              </span>
            </figcaption>
          </figure>
        ))}
      </div>
    </>
  )
}

function videoFrame(address: string) {
  const youtube = /(?:v=|youtu\.be\/)([\w-]{6,20})$/.exec(address)?.[1]
  if (youtube) return `https://www.youtube-nocookie.com/embed/${youtube}?autoplay=1`
  const vimeo = /vimeo\.com\/(\d{4,12})$/.exec(address)?.[1]
  return vimeo && `https://player.vimeo.com/video/${vimeo}?autoplay=1&dnt=1`
}

function Video({ block, isFirst }: Props) {
  const [isPlaying, setIsPlaying] = useState(false)
  const frame = videoFrame(text(block, 'video'))
  const title = text(block, 'title') || 'Video'
  if (!frame) return null
  return (
    <>
      <Title block={block} isFirst={isFirst} />
      <figure className="video">
        {isPlaying ? (
          <iframe src={frame} title={title} allow="autoplay; fullscreen; picture-in-picture" sandbox="allow-scripts allow-same-origin allow-presentation" />
        ) : (
          <button
            type="button"
            aria-label={t('Play: {title}', { title })}
            style={block.poster ? { backgroundImage: `url(${imageUrl(text(block, 'poster'))})` } : undefined}
            onClick={() => setIsPlaying(true)}
          >
            <Icon name="play" />
          </button>
        )}
        {text(block, 'caption') && <figcaption>{text(block, 'caption')}</figcaption>}
      </figure>
    </>
  )
}

function Ticker({ block }: Props) {
  const words = (items: BlockItem[], isCopy: boolean) => (
    <ul aria-hidden={isCopy}>
      {items.map((item, i) => (
        <li key={i}>{item.text}</li>
      ))}
    </ul>
  )
  const items = block.items ?? []
  if (items.length === 0) return null
  // Short lists repeat, so the line is always full.
  const filled = Array.from({ length: Math.ceil(12 / items.length) }, () => items).flat()
  return (
    <div className="ticker" data-speed={text(block, 'speed')} data-size={text(block, 'size')}>
      <p className="hidden">{items.map((item) => item.text).join(', ')}</p>
      {words(filled, true)}
      {words(filled, true)}
    </div>
  )
}

function Contact({ block, describe, isFirst }: Props) {
  const [phone, email, map] = [text(block, 'phone'), text(block, 'email'), text(block, 'map')]
  return (
    <div className="contact">
      <div>
        <Title block={block} isFirst={isFirst} />
        {text(block, 'address') && <address className="lines">{text(block, 'address')}</address>}
        {map && <Link href={map}>{t('Show on a map')}</Link>}
        {text(block, 'hours') && <p className="lines">{text(block, 'hours')}</p>}
        {phone && (
          <p>
            <a href={`tel:${phone.replace(/[^\d+]/g, '')}`}>{phone}</a>
          </p>
        )}
        {email && (
          <p>
            <a href={`mailto:${email}`}>{email}</a>
          </p>
        )}
      </div>
      <Picture id={block.image} text={describe(block.image)} />
    </div>
  )
}

function Countdown({ block, isFirst }: Props) {
  const { front } = useShop()
  const seconds = useSecondsUntil(text(block, 'until') || (front.eventEndsAt ?? ''))
  if (seconds === undefined) return null
  return (
    <div className="countdown" data-layout={text(block, 'layout')}>
      <div>
        <Title block={block} isFirst={isFirst} />
        {text(block, 'text') && <p {...editable('text')}>{text(block, 'text')}</p>}
      </div>
      <Clock block={block} seconds={seconds} />
      <ButtonLink label={text(block, 'button')} href={text(block, 'link')} />
    </div>
  )
}

function Prices({ block, isFirst }: Props) {
  return (
    <div className="prices" data-layout={text(block, 'layout')} data-columns={text(block, 'columns')}>
      <Title block={block} isFirst={isFirst} />
      {text(block, 'text') && <p {...editable('text')}>{text(block, 'text')}</p>}
      <ul>
        {(block.items ?? []).map((item, i) =>
          item.isGroup ? (
            <li key={i} className="price-group">
              <h3 {...editable(`items.${i}.name`)}>{item.name}</h3>
              {item.detail && <small>{item.detail}</small>}
            </li>
          ) : (
            <li key={i}>
              <span {...editable(`items.${i}.name`)}>{item.name}</span>
              <span className="price" {...editable(`items.${i}.price`)}>{item.price}</span>
              {item.detail && <small>{item.detail}</small>}
            </li>
          ),
        )}
      </ul>
    </div>
  )
}

function Steps({ block, describe, isFirst }: Props) {
  return (
    <>
      <Title block={block} isFirst={isFirst} />
      <ol className="how" data-layout={text(block, 'layout')}>
        {(block.items ?? []).map((item, i) => (
          <li key={i}>
            <span className="number" aria-hidden="true">
              {i + 1}
            </span>
            <div>
              <h3 {...editable(`items.${i}.title`)}>{item.title}</h3>
              {item.text && <p {...editable(`items.${i}.text`)}>{item.text}</p>}
            </div>
            <Picture id={item.image} text={describe(item.image)} />
          </li>
        ))}
      </ol>
    </>
  )
}

const views: Record<string, (props: Props) => ReactNode> = {
  hero: Hero,
  products: Products,
  kinds: Kinds,
  gallery: Gallery,
  points: Points,
  quotes: Quotes,
  video: Video,
  ticker: Ticker,
  contact: Contact,
  countdown: Countdown,
  prices: Prices,
  steps: Steps,
  collage: Collage,
  spots: ({ block, describe, isFirst }) => (
    <>
      <Title block={block} isFirst={isFirst} />
      <Spots block={block} describe={describe} />
    </>
  ),
  compare: ({ block, describe, isFirst }) => (
    <>
      <Title block={block} isFirst={isFirst} />
      <Compare block={block} describe={describe} />
    </>
  ),
  word: ({ block }) => (text(block, 'link') ? <Link href={text(block, 'link')}><GiantWord block={block} /></Link> : <GiantWord block={block} />),
  text: ({ block, isFirst }) => (
    <div className="text-block" data-align={text(block, 'align')} data-columns={text(block, 'columns')}>
      <Title block={block} isFirst={isFirst} />
      <div className="prose">
        <RichText text={text(block, 'text')} />
      </div>
    </div>
  ),
  picture: ({ block, describe }) => {
    const picture = <Picture id={block.image} text={text(block, 'caption') || describe(block.image)} />
    return (
      <figure className="single" data-shape={text(block, 'shape')}>
        {text(block, 'link') ? <Link href={text(block, 'link')}>{picture}</Link> : picture}
        {text(block, 'caption') && <figcaption>{text(block, 'caption')}</figcaption>}
      </figure>
    )
  },
  split: ({ block, describe, isFirst }) => (
    <div className="split" data-side={text(block, 'side')} data-ratio={text(block, 'ratio')} data-image={Boolean(block.image)}>
      <Picture id={block.image} text={describe(block.image)} />
      <div className="prose">
        <Title block={block} isFirst={isFirst} />
        <RichText text={text(block, 'text')} />
        <ButtonLink label={text(block, 'button')} href={text(block, 'link')} />
      </div>
    </div>
  ),
  questions: ({ block, isFirst }) => (
    <>
      <Title block={block} isFirst={isFirst} />
      <div className="questions">
        {(block.items ?? []).map((item, i) => (
          <details key={i}>
            <summary {...editable(`items.${i}.question`)}>{item.question}</summary>
            <RichText text={item.answer ?? ''} />
          </details>
        ))}
      </div>
    </>
  ),
  call: ({ block, isFirst }) => (
    <div
      className="call"
      data-layout={text(block, 'layout')}
      style={block.image ? { backgroundImage: `url(${imageUrl(text(block, 'image'))})` } : undefined}
      data-image={Boolean(block.image)}
    >
      <div>
        <Title block={block} isFirst={isFirst} />
        {text(block, 'text') && <p {...editable('text')}>{text(block, 'text')}</p>}
        <ButtonLink label={text(block, 'button')} href={text(block, 'link')} />
      </div>
    </div>
  ),
  divider: ({ block }) => <div className="divider" data-shape={text(block, 'shape')} role="presentation" />,
}

/** A background of its own. The letters on it become dark or light, so they can always be read. */
function backgroundOf(block: Block): CSSProperties | undefined {
  const [first, second] = [text(block, 'color'), text(block, 'color2')]
  switch (block.background) {
    case 'own':
      return { background: first, '--on-block': lettersOn(first) } as CSSProperties
    case 'fade':
      return { background: `linear-gradient(120deg, ${first}, ${second})`, '--on-block': lettersOn(first, second) } as CSSProperties
    case 'picture':
      return block.backdrop
        ? ({ background: `linear-gradient(rgb(0 0 0 / .55), rgb(0 0 0 / .55)), url(${imageUrl(text(block, 'backdrop'))}) center / cover`, '--on-block': '#ffffff' } as CSSProperties)
        : undefined
  }
}

const titleSizes = ['huge', 'small']

/** @param isFirst The first visible block has the main heading of the page. */
export function BlockView({ block, images, index, isFirst }: { block: Block; images: PageImage[]; index: number; isFirst: boolean }) {
  const { theme } = useShop().front
  const View = views[block.type]
  if (!View) return null
  return (
    <section
      className="block"
      style={backgroundOf(block)}
      data-type={block.type}
      data-background={block.background === 'picture' && !block.backdrop ? 'none' : block.background}
      data-space={block.space}
      data-width={block.width}
      data-edge={block.background === 'none' ? 'straight' : block.edge}
      data-enter={block.enter}
      data-device={block.device}
      data-heading={block.titleStyle === 'theme' || titleSizes.includes(text(block, 'titleStyle')) ? theme.headingStyle : block.titleStyle}
      data-title-size={titleSizes.includes(text(block, 'titleStyle')) ? block.titleStyle : undefined}
      data-index={index}
    >
      <div className="inner">
        <View block={block} isFirst={isFirst} describe={(id) => images.find((i) => i.id === id)?.description ?? ''} />
      </div>
    </section>
  )
}
