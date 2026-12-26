import { useEffect, useRef, useState } from 'react'
import { Sign } from './sign'
import { can } from '../features/account/user-context'
import type { User } from '../features/account/types'
import { hasRepairs, takesGiftCards, usesMakingList, usesReviews, usesTableCodes } from '../shared/lib/format'
import { t } from '../shared/i18n/t'

type Entry = [key: string, label: string, isShown: (user: User) => boolean]

interface Section {
  name: string
  sign: string
  entries: Entry[]
}

/** An AI with the access of an owner does not manage people or security. */
const isOwnerInPerson = (user: User) => user.isOwner && user.type === 'Human'

/** What the person may use, in the order of a day in the shop. The server checks every request again. */
const sections: Section[] = [
  { name: t('Home'), sign: 'home', entries: [['home', t('Today'), () => true]] },
  {
    name: t('Counter'),
    sign: 'counter',
    entries: [
      ['sell', t('Sell'), (u) => can(u, 'Sell')],
      ['to-make', t('To make'), (u) => usesMakingList() && can(u, 'MakeOrders', 'Sell')],
      ['orders', t('Orders'), (u) => can(u, 'Sell', 'TakeReturns', 'ViewOrders')],
      ['repairs', t('Repairs'), (u) => hasRepairs() && can(u, 'RepairGoods', 'Sell')],
      ['gift-cards', t('Gift cards'), (u) => takesGiftCards() && can(u, 'Sell', 'ConfirmPayments', 'KeepBooks')],
      ['customers', t('Customers'), (u) => can(u, 'ManageCustomers')],
      ['customer-groups', t('Groups of customers'), (u) => can(u, 'ManageProducts', 'ManageCustomers')],
      ['cash', t('Cash shifts'), (u) => can(u, 'ManageCash')],
      ['till', t('Till without a connection'), (u) => can(u, 'Sell')],
      ['offline-sales', t('Offline sales'), (u) => isOwnerInPerson(u) || (u.type === 'Human' && can(u, 'ReviewOfflineSales'))],
      ['table-codes', t('Codes on the tables'), (u) => usesTableCodes() && can(u, 'PrepareConfiguration')],
    ],
  },
  {
    name: t('Online'),
    sign: 'online',
    entries: [
      ['new-order', t('Write down an order'), (u) => can(u, 'ManageOnlineOrders')],
      ['online-orders', t('Online orders'), (u) => can(u, 'ManageOnlineOrders', 'ConfirmPayments', 'ApproveRefunds')],
      ['reviews', t('Reviews'), (u) => usesReviews() && can(u, 'ManageProducts')],
      ['deliveries', t('My deliveries'), (u) => can(u, 'Deliver')],
      ['delivery-cash', t('Money from carriers'), (u) => can(u, 'ConfirmPayments')],
      ['carriers', t('Carriers'), isOwnerInPerson],
      ['marketplaces', t('Marketplaces'), (u) => can(u, 'ManageProducts', 'ManageOnlineOrders')],
    ],
  },
  {
    name: t('Goods'),
    sign: 'goods',
    entries: [
      ['stock', t('Stock'), () => true],
      ['new-product', t('New product'), (u) => can(u, 'ManageProducts')],
      ['categories', t('Categories'), (u) => can(u, 'ManageProducts')],
      ['import', t('Import and export'), (u) => can(u, 'ManageProducts')],
      ['labels', t('Labels'), (u) => can(u, 'ManageProducts', 'ReceiveGoods', 'Sell')],
      ['receive', t('Receive goods'), (u) => can(u, 'ReceiveGoods')],
      ['expiry', t('Expiry dates'), (u) => can(u, 'ReceiveGoods', 'AdjustStock', 'ViewLedger', 'Sell')],
      ['reorder', t('What to reorder'), (u) => can(u, 'ReceiveGoods')],
      ['transfers', t('Move goods'), (u) => can(u, 'MoveStock')],
      ['count', t('Count stock'), (u) => can(u, 'AdjustStock')],
      ['write-off', t('Damaged or lost'), (u) => can(u, 'AdjustStock')],
      ['suppliers', t('Suppliers'), (u) => can(u, 'ReceiveGoods', 'PaySuppliers', 'KeepBooks')],
      ['ledger', t('Stock ledger'), (u) => can(u, 'ViewLedger')],
    ],
  },
  {
    name: t('Shop'),
    sign: 'shop',
    entries: [
      ['design', t('Design'), (u) => can(u, 'PrepareConfiguration')],
      ['pictures', t('Pictures'), (u) => can(u, 'ManageProducts', 'PrepareConfiguration')],
      ['web-shop', t('Web shop'), (u) => can(u, 'PrepareConfiguration')],
    ],
  },
  { name: t('Reports'), sign: 'reports', entries: [['reports', t('Reports'), (u) => can(u, 'ViewReports')], ['money', t('Money'), (u) => can(u, 'KeepBooks')], ['books', t('Books'), (u) => can(u, 'KeepBooks')], ['invoices', t('Invoices'), (u) => can(u, 'KeepBooks')], ['expenses', t('Expenses'), (u) => can(u, 'KeepBooks')]] },
  {
    name: t('Set up'),
    sign: 'setup',
    entries: [
      ['quick-start', t('Quick start'), (u) => can(u, 'PrepareConfiguration')],
      ['product-types', t('Product types'), (u) => can(u, 'PrepareConfiguration')],
      ['rules', t('Shop rules'), (u) => can(u, 'PrepareConfiguration')],
      ['locations', t('Locations'), (u) => u.type === 'Human' && can(u, 'PublishConfiguration')],
      ['settings', t('Shop settings'), (u) => can(u, 'PrepareConfiguration')],
      ['configuration', t('Configuration'), (u) => can(u, 'PrepareConfiguration', 'PublishConfiguration')],
      ['gateways', t('Payment gateways'), isOwnerInPerson],
    ],
  },
  {
    name: t('People'),
    sign: 'people',
    entries: [
      ['staff', t('Staff'), isOwnerInPerson],
      ['roles', t('Roles'), isOwnerInPerson],
      ['security', t('Security'), isOwnerInPerson],
      ['ai', 'AI', isOwnerInPerson],
      ['audit-log', t('Audit log'), (u) => can(u, 'ViewAuditLog')],
      ['account', t('My account'), () => true],
    ],
  },
]

/** Pages that have no entry of their own belong to the page they are opened from. */
const parents: Record<string, string> = { products: 'stock', receipt: 'orders', 'ai-workers': 'ai', 'ai-assistants': 'ai', 'ai-employees': 'ai', pay: 'sell', supplier: 'suppliers', 'send-back': 'suppliers' }

const shownTo = (user: User) =>
  sections.map((s) => ({ ...s, entries: s.entries.filter(([, , isShown]) => isShown(user)) })).filter((s) => s.entries.length > 0)

const sectionOf = (shown: Section[], page = '') => shown.find((s) => s.entries.some(([key]) => key === (parents[page] ?? page)))

/** The sections of the application. Each opens its first page. */
export function Rail({ user, current }: { user: User; current?: string }) {
  const shown = shownTo(user)
  const active = sectionOf(shown, current)
  const links = useRef<HTMLElement>(null)
  useEffect(() => {
    links.current?.querySelector('[aria-current]')?.scrollIntoView({ block: 'nearest', inline: 'center' })
  }, [active?.name])
  return (
    <nav ref={links} aria-label={t('Main')} className="rail-links">
      {shown.map((section) => (
        <a key={section.name} href={`#/${section.entries[0]![0]}`} aria-current={section === active ? 'true' : undefined}>
          <Sign name={section.sign} />
          <span>{section.name}</span>
        </a>
      ))}
    </nav>
  )
}

/** The pages of the section that is open. */
export function PageTabs({ user, current }: { user: User; current?: string }) {
  const active = sectionOf(shownTo(user), current)
  const strip = useRef<HTMLElement>(null)
  // On a small screen, the open page can be outside of the visible part.
  useEffect(() => {
    strip.current?.querySelector('[aria-current]')?.scrollIntoView({ block: 'nearest', inline: 'center' })
  }, [current])
  if (!active) return <span className="page-tabs" />
  return (
    <nav ref={strip} aria-label={active.name} className="page-tabs">
      {active.entries.map(([key, label]) => (
        <a key={key} href={`#/${key}`} aria-current={key === (parents[current ?? ''] ?? current) ? 'page' : undefined}>
          {label}
        </a>
      ))}
    </nav>
  )
}

/** Opens any page with a few letters: Ctrl+K, or the button. */
export function GoTo({ user }: { user: User }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const [text, setText] = useState('')
  const [chosen, setChosen] = useState(0)
  const show = () => {
    setText('')
    setChosen(0)
    if (!dialog.current?.open) dialog.current?.showModal()
  }
  useEffect(() => {
    const open = (e: KeyboardEvent) => {
      if (e.key.toLowerCase() !== 'k' || !(e.ctrlKey || e.metaKey)) return
      e.preventDefault()
      show()
    }
    window.addEventListener('keydown', open)
    return () => window.removeEventListener('keydown', open)
  }, [])
  const words = text.trim().toLowerCase()
  const found = shownTo(user)
    .flatMap((s) => s.entries.map(([key, label]) => ({ key, label, section: s.name, sign: s.sign })))
    .filter((e) => `${e.label} ${e.section}`.toLowerCase().includes(words))
    // What starts with the letters comes first, so "stock" opens the stock and not the stock ledger.
    .sort((a, b) => Number(b.label.toLowerCase().startsWith(words)) - Number(a.label.toLowerCase().startsWith(words)) || (words ? a.label.length - b.label.length : 0))
  const go = (key?: string) => {
    if (key) window.location.hash = `#/${key}`
    dialog.current?.close()
  }
  return (
    <>
      <button type="button" className="secondary go-to" aria-label={t('Go to a page')} onClick={show}>
        <Sign name="search" />
        <span>{t('Find a page')}</span>
        <kbd>{t('Ctrl K')}</kbd>
      </button>
      <dialog ref={dialog} className="go-to-dialog" aria-label={t('Go to a page')}>
        <form
          onSubmit={(e) => {
            e.preventDefault()
            go(found[chosen]?.key)
          }}
        >
          <input
            aria-label={t('Name of the page')}
            placeholder={t('Where to?')}
            value={text}
            autoFocus
            onChange={(e) => {
              setText(e.target.value)
              setChosen(0)
            }}
            onKeyDown={(e) => {
              if (e.key !== 'ArrowDown' && e.key !== 'ArrowUp') return
              e.preventDefault()
              setChosen((n) => Math.max(0, Math.min(found.length - 1, n + (e.key === 'ArrowDown' ? 1 : -1))))
            }}
          />
          <div className="go-to-list">
            {found.map(({ key, label, section, sign }, i) => (
              <button key={key} type="button" className="plain" aria-label={label} data-chosen={i === chosen} onPointerEnter={() => setChosen(i)} onClick={() => go(key)}>
                <Sign name={sign} />
                <span>{label}</span>
                <small>{section}</small>
              </button>
            ))}
          </div>
          {found.length === 0 && <p className="muted">{t('No page has this name.')}</p>}
        </form>
      </dialog>
    </>
  )
}
