import { useState, type ReactNode } from 'react'
import { Icon } from '../components/icon'
import { Picture, imageUrl } from '../components/picture'
import { ProductGrid } from '../components/product-grid'
import { RichText } from '../components/rich-text'
import { Link } from '../router'
import { useShop } from '../shop-context'
import type { Block, BlockItem, PageImage, ProductList } from '../types'
import { useLoad } from '../../shared/hooks/use-load'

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
  return isFirst ? <h1>{title}</h1> : <h2>{title}</h2>
}

function ButtonLink({ label, href, second }: { label: string; href: string; second?: boolean }) {
  if (!label) return null
  return (
    <Link className={second ? 'button second' : 'button'} href={href || '/products'}>
      {label}
    </Link>
  )
}

function Hero({ block, describe, isFirst }: Props) {
  const Heading = isFirst ? 'h1' : 'h2'
  return (
    <div className="hero" data-layout={text(block, 'layout')} data-height={text(block, 'height')} data-image={Boolean(block.image)}>
      <div className="hero-text">
        {text(block, 'eyebrow') && <p className="eyebrow">{text(block, 'eyebrow')}</p>}
        <Heading>{text(block, 'title')}</Heading>
        {text(block, 'text') && <p className="lead">{text(block, 'text')}</p>}
        <div className="actions">
          <ButtonLink label={text(block, 'button')} href={text(block, 'link')} />
          <ButtonLink label={text(block, 'button2')} href={text(block, 'link2')} second />
        </div>
      </div>
      {block.layout !== 'type' && <Picture id={block.image} text={describe(block.image)} />}
    </div>
  )
}

function Products({ block, isFirst }: Props) {
  const { front } = useShop()
  const kind = text(block, 'kind')
  const sort = { newest: 'Newest', cheapest: 'Cheapest', name: 'Name' }[text(block, 'sort')] ?? 'Newest'
  const query = new URLSearchParams({ sort, size: String(block.count), ...(kind && { kind }), ...(block.onlyInStock === true && { inStock: 'true' }) })
  const { data } = useLoad<ProductList>(`/web-shop/products?${query}`)
  // A block without products would only show a title, so it stays away.
  if (data?.products.length === 0) return null
  return (
    <>
      <div className="title-row">
        <Title block={block} isFirst={isFirst} />
        {text(block, 'button') && (
          <Link className="more" href={kind ? `/products?kind=${kind}` : '/products'}>
            {text(block, 'button')}
          </Link>
        )}
      </div>
      <ProductGrid products={data?.products ?? []} layout={block.layout === 'theme' ? String(front.theme.productList) : text(block, 'layout')} />
    </>
  )
}

function Kinds({ block, describe, isFirst }: Props) {
  const { kinds } = useShop()
  return (
    <>
      <Title block={block} isFirst={isFirst} />
      <ul className="kinds" data-layout={text(block, 'layout')}>
        {(block.items ?? []).map((item, i) => (
          <li key={i}>
            <Link href={item.kind ? `/products?kind=${item.kind}` : '/products'}>
              <Picture id={item.image} text={describe(item.image)} />
              <span>{item.label || kinds.find((k) => k.key === item.kind)?.name || 'All products'}</span>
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
              <h3>{item.title}</h3>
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
            aria-label={`Play: ${title}`}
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
        {map && <Link href={map}>Show on a map</Link>}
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
            <summary>{item.question}</summary>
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
        {text(block, 'text') && <p>{text(block, 'text')}</p>}
        <ButtonLink label={text(block, 'button')} href={text(block, 'link')} />
      </div>
    </div>
  ),
  divider: ({ block }) => <div className="divider" data-shape={text(block, 'shape')} role="presentation" />,
}

export function BlockView({ block, images, index }: { block: Block; images: PageImage[]; index: number }) {
  const View = views[block.type]
  if (!View) return null
  return (
    <section className="block" data-type={block.type} data-background={block.background} data-space={block.space} data-width={block.width} data-index={index}>
      <div className="inner">
        <View block={block} isFirst={index === 0} describe={(id) => images.find((i) => i.id === id)?.description ?? ''} />
      </div>
    </section>
  )
}
