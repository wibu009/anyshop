import { isDivided } from '../../shared/lib/units'
import { useEffect, useRef, useState, type ReactNode } from 'react'
import { Icon } from './icon'
import { Picture } from './picture'
import { RichText } from './rich-text'
import { TextTools } from './text-tools'
import { useCart } from '../cart'
import { Link, navigate, useLocation } from '../router'
import { useShop } from '../shop-context'
import { shopName } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'
import { BrightnessButton, LanguageChoice } from './comfort'

function Brand() {
  const { front } = useShop()
  return (
    <Link className="brand" href={front.isOnlyForOrders ? '/track' : '/'}>
      {front.theme.logo ? <Picture id={front.theme.logo} text={front.logoText || shopName()} /> : shopName()}
    </Link>
  )
}

function MenuLinks({ onClick }: { onClick?: () => void }) {
  const { front } = useShop()
  const { pathname } = useLocation()
  const links = [{ href: '/products', title: t('Products') }, ...front.pages.filter((p) => p.inMenu && p.key !== 'home').map((p) => ({ href: `/${p.key}`, title: p.title }))]
  return (
    <nav aria-label={t('Shop')}>
      {links.map((link) => (
        <Link key={link.href} href={link.href} aria-current={pathname === link.href ? 'page' : undefined} onClick={onClick}>
          {link.title}
        </Link>
      ))}
    </nav>
  )
}

function SearchForm({ onSearch }: { onSearch?: () => void }) {
  const [text, setText] = useState('')
  return (
    <form
      className="search"
      role="search"
      onSubmit={(e) => {
        e.preventDefault()
        navigate(`/products?search=${encodeURIComponent(text)}`)
        onSearch?.()
      }}
    >
      <input type="search" aria-label={t('Search products')} placeholder={t('Search')} value={text} maxLength={100} onChange={(e) => setText(e.target.value)} />
      <button aria-label={t('Search')}>
        <Icon name="search" />
      </button>
    </form>
  )
}

function CartLink() {
  const count = useCart().reduce((sum, item) => sum + (isDivided(item.unit) ? 1 : item.quantity), 0)
  return (
    <Link className="cart-link" href="/cart" aria-label={t('Cart, {count} {part}', { count, part: count === 1 ? t('piece') : t('pieces') })}>
      <Icon name="cart" />
      {count > 0 && <span className="count">{count}</span>}
    </Link>
  )
}

/** On a small screen, and for the slim header, the menu opens over the page. */
function MenuDialog() {
  const dialog = useRef<HTMLDialogElement>(null)
  const close = () => dialog.current?.close()
  return (
    <>
      <button type="button" className="menu-button" aria-label={t('Menu')} onClick={() => dialog.current?.showModal()}>
        <Icon name="menu" />
      </button>
      <dialog ref={dialog} className="menu-dialog" aria-label={t('Menu')} onClick={(e) => e.target === dialog.current && close()}>
        <button type="button" className="plain" aria-label={t('Close the menu')} onClick={close}>
          <Icon name="close" />
        </button>
        <SearchForm onSearch={close} />
        <MenuLinks onClick={close} />
      </dialog>
    </>
  )
}

export function Shell({ children }: { children: ReactNode }) {
  const { front } = useShop()
  const { theme } = front
  const { pathname } = useLocation()
  const main = useRef<HTMLElement>(null)
  const isFirst = useRef(true)
  // Someone who cannot see the page hears that it changed.
  useEffect(() => {
    if (isFirst.current) isFirst.current = false
    else main.current?.focus({ preventScroll: true })
  }, [pathname])

  return (
    <>
      <a className="skip" href="#content" onClick={(e) => (e.preventDefault(), main.current?.focus())}>
        {t('Go to the content')}
      </a>
      {!front.isOpen && !front.isOnlyForOrders && (
        <p className="preview-note">
          {t('The web shop is closed. Only you see it, because you are signed in. {link}', { link: <a href="/admin/#/web-shop">{t('Open it')}</a> })}
        </p>
      )}
      {theme.announcement && <p className="announcement">{String(theme.announcement)}</p>}
      <header className="shop-header" data-layout={theme.header} data-sticky={theme.stickyHeader}>
        <div className="inner">
          {!front.isOnlyForOrders && <MenuDialog />}
          <Brand />
          {!front.isOnlyForOrders && <MenuLinks />}
          <div className="tools">
            {!front.isOnlyForOrders && <SearchForm />}
            {theme.textTools === true && <TextTools />}
            <BrightnessButton />
            {front.hasAccounts && (
              <Link className="cart-link" href="/account" aria-label={t('My account')}>
                <Icon name="person" />
              </Link>
            )}
            {!front.isOnlyForOrders && <CartLink />}
          </div>
        </div>
      </header>
      <main id="content" ref={main} tabIndex={-1}>
        {children}
      </main>
      <footer className="shop-footer" data-layout={theme.footer}>
        <div className="inner">
          <div>
            <strong className="brand">{shopName()}</strong>
            <RichText text={String(theme.footerNote ?? '')} />
          </div>
          <nav aria-label={t('Footer')}>
            {!front.isOnlyForOrders && <Link href="/products">{t('Products')}</Link>}
            {front.pages
              .filter((p) => p.inFooter && p.key !== 'home')
              .map((p) => (
                <Link key={p.key} href={`/${p.key}`}>
                  {p.title}
                </Link>
              ))}
            <Link href="/track">{t('Where is my order?')}</Link>
          </nav>
          <LanguageChoice />
        </div>
      </footer>
    </>
  )
}
