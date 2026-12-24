import { useEffect, useRef, useState } from 'react'
import { Sign } from './sign'
import { can } from '../features/account/user-context'
import type { User } from '../features/account/types'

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
  { name: 'Home', sign: 'home', entries: [['home', 'Today', () => true]] },
  {
    name: 'Counter',
    sign: 'counter',
    entries: [
      ['sell', 'Sell', (u) => can(u, 'Sell')],
      ['orders', 'Orders', (u) => can(u, 'Sell', 'TakeReturns', 'ViewOrders')],
      ['cash', 'Cash shifts', (u) => can(u, 'ManageCash')],
      ['till', 'Till without a connection', (u) => can(u, 'Sell')],
      ['offline-sales', 'Offline sales', (u) => isOwnerInPerson(u) || (u.type === 'Human' && can(u, 'ReviewOfflineSales'))],
    ],
  },
  {
    name: 'Online',
    sign: 'online',
    entries: [
      ['online-orders', 'Online orders', (u) => can(u, 'ManageOnlineOrders', 'ConfirmPayments', 'ApproveRefunds')],
      ['delivery-cash', 'Money from carriers', (u) => can(u, 'ConfirmPayments')],
    ],
  },
  {
    name: 'Goods',
    sign: 'goods',
    entries: [
      ['stock', 'Stock', () => true],
      ['new-product', 'New product', (u) => can(u, 'ManageProducts')],
      ['receive', 'Receive goods', (u) => can(u, 'ReceiveGoods')],
      ['reorder', 'What to reorder', (u) => can(u, 'ReceiveGoods')],
      ['count', 'Count stock', (u) => can(u, 'AdjustStock')],
      ['write-off', 'Damaged or lost', (u) => can(u, 'AdjustStock')],
      ['suppliers', 'Suppliers', (u) => can(u, 'ReceiveGoods')],
      ['ledger', 'Stock ledger', (u) => can(u, 'ViewLedger')],
    ],
  },
  {
    name: 'Shop',
    sign: 'shop',
    entries: [
      ['design', 'Design', (u) => can(u, 'PrepareConfiguration')],
      ['pictures', 'Pictures', (u) => can(u, 'ManageProducts', 'PrepareConfiguration')],
      ['web-shop', 'Web shop', (u) => can(u, 'PrepareConfiguration')],
    ],
  },
  { name: 'Reports', sign: 'reports', entries: [['reports', 'Reports', (u) => can(u, 'ViewReports')], ['books', 'Books', (u) => can(u, 'KeepBooks')], ['expenses', 'Expenses', (u) => can(u, 'KeepBooks')]] },
  {
    name: 'Set up',
    sign: 'setup',
    entries: [
      ['quick-start', 'Quick start', (u) => can(u, 'PrepareConfiguration')],
      ['product-types', 'Product types', (u) => can(u, 'PrepareConfiguration')],
      ['rules', 'Shop rules', (u) => can(u, 'PrepareConfiguration')],
      ['settings', 'Shop settings', (u) => can(u, 'PrepareConfiguration')],
      ['configuration', 'Configuration', (u) => can(u, 'PrepareConfiguration', 'PublishConfiguration')],
      ['gateways', 'Payment gateways', isOwnerInPerson],
    ],
  },
  {
    name: 'People',
    sign: 'people',
    entries: [
      ['staff', 'Staff', isOwnerInPerson],
      ['roles', 'Roles', isOwnerInPerson],
      ['security', 'Security', isOwnerInPerson],
      ['ai', 'AI', isOwnerInPerson],
      ['audit-log', 'Audit log', (u) => can(u, 'ViewAuditLog')],
      ['account', 'My account', () => true],
    ],
  },
]

/** Pages that have no entry of their own belong to the page they are opened from. */
const parents: Record<string, string> = { products: 'stock', receipt: 'orders', 'ai-workers': 'ai', 'ai-assistants': 'ai', 'ai-employees': 'ai' }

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
    <nav ref={links} aria-label="Main" className="rail-links">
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
      <button type="button" className="secondary go-to" aria-label="Go to a page" onClick={show}>
        <Sign name="search" />
        <span>Find a page</span>
        <kbd>Ctrl K</kbd>
      </button>
      <dialog ref={dialog} className="go-to-dialog" aria-label="Go to a page">
        <form
          onSubmit={(e) => {
            e.preventDefault()
            go(found[chosen]?.key)
          }}
        >
          <input
            aria-label="Name of the page"
            placeholder="Where to?"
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
          {found.length === 0 && <p className="muted">No page has this name.</p>}
        </form>
      </dialog>
    </>
  )
}
