import { useEffect, useRef, useState } from 'react'
import { can } from '../features/account/user-context'
import type { User } from '../features/account/types'

type Entry = [key: string, label: string, isShown: (user: User) => boolean]

/** An AI with the access of an owner does not manage people or security. */
const isOwnerInPerson = (user: User) => user.isOwner && user.type === 'Human'

/** The menu shows what the person may use, in the order of a day in the shop. The server checks every request again. */
const groups: [name: string, entries: Entry[]][] = [
  [
    'Counter',
    [
      ['sell', 'Sell', (u) => can(u, 'Sell')],
      ['till', 'Till without a connection', (u) => can(u, 'Sell')],
      ['offline-sales', 'Offline sales', (u) => isOwnerInPerson(u) || (u.type === 'Human' && can(u, 'ReviewOfflineSales'))],
      ['cash', 'Cash shifts', (u) => can(u, 'ManageCash')],
      ['orders', 'Orders', (u) => can(u, 'Sell', 'TakeReturns', 'ViewOrders')],
    ],
  ],
  [
    'Online',
    [
      ['online-orders', 'Online orders', (u) => can(u, 'ManageOnlineOrders', 'ConfirmPayments', 'ApproveRefunds')],
      ['delivery-cash', 'Money from carriers', (u) => can(u, 'ConfirmPayments')],
      ['web-shop', 'Web shop', (u) => can(u, 'PrepareConfiguration')],
      ['design', 'Design', (u) => can(u, 'PrepareConfiguration')],
      ['pictures', 'Pictures', (u) => can(u, 'ManageProducts', 'PrepareConfiguration')],
    ],
  ],
  [
    'Goods',
    [
      ['stock', 'Stock', () => true],
      ['new-product', 'New product', (u) => can(u, 'ManageProducts')],
      ['reorder', 'What to reorder', (u) => can(u, 'ReceiveGoods')],
      ['receive', 'Receive goods', (u) => can(u, 'ReceiveGoods')],
      ['count', 'Count stock', (u) => can(u, 'AdjustStock')],
      ['write-off', 'Damaged or lost', (u) => can(u, 'AdjustStock')],
      ['ledger', 'Stock ledger', (u) => can(u, 'ViewLedger')],
      ['suppliers', 'Suppliers', (u) => can(u, 'ReceiveGoods')],
      ['reports', 'Reports', (u) => can(u, 'ViewReports')],
    ],
  ],
  [
    'Set up',
    [
      ['quick-start', 'Quick start', (u) => can(u, 'PrepareConfiguration')],
      ['product-types', 'Product types', (u) => can(u, 'PrepareConfiguration')],
      ['settings', 'Shop settings', (u) => can(u, 'PrepareConfiguration')],
      ['configuration', 'Configuration', (u) => can(u, 'PrepareConfiguration', 'PublishConfiguration')],
    ],
  ],
  [
    'People',
    [
      ['staff', 'Staff', isOwnerInPerson],
      ['roles', 'Roles', isOwnerInPerson],
      ['security', 'Security', isOwnerInPerson],
      ['gateways', 'Payment gateways', isOwnerInPerson],
      ['ai-assistants', 'AI assistants', isOwnerInPerson],
      ['ai-workers', 'AI workers', isOwnerInPerson],
      ['audit-log', 'Audit log', (u) => can(u, 'ViewAuditLog')],
      ['account', 'My account', () => true],
    ],
  ],
]

const shownTo = (user: User) =>
  groups.map(([name, entries]) => [name, entries.filter(([, , isShown]) => isShown(user))] as const).filter(([, entries]) => entries.length > 0)

export function Menu({ user, current }: { user: User; current?: string }) {
  return (
    <nav aria-label="Main">
      {shownTo(user).map(([name, entries]) => (
        <div key={name} className="menu-group">
          <h2>{name}</h2>
          {entries.map(([key, label]) => (
            <a key={key} href={`#/${key}`} aria-current={key === current ? 'page' : undefined}>
              {label}
            </a>
          ))}
        </div>
      ))}
    </nav>
  )
}

/** Opens any page with a few letters: Ctrl+K, or the button. */
export function GoTo({ user }: { user: User }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const [text, setText] = useState('')
  useEffect(() => {
    const open = (e: KeyboardEvent) => {
      if (e.key.toLowerCase() !== 'k' || !(e.ctrlKey || e.metaKey)) return
      e.preventDefault()
      setText('')
      if (!dialog.current?.open) dialog.current?.showModal()
    }
    window.addEventListener('keydown', open)
    return () => window.removeEventListener('keydown', open)
  }, [])
  const found = shownTo(user)
    .flatMap(([, entries]) => entries)
    .filter(([, label]) => label.toLowerCase().includes(text.trim().toLowerCase()))
  const go = (key?: string) => {
    if (key) window.location.hash = `#/${key}`
    dialog.current?.close()
  }
  return (
    <>
      <button type="button" className="secondary go-to" onClick={() => (setText(''), dialog.current?.showModal())}>
        Go to… <kbd>Ctrl K</kbd>
      </button>
      <dialog ref={dialog} className="go-to-dialog" aria-label="Go to a page">
        <form
          onSubmit={(e) => {
            e.preventDefault()
            go(found[0]?.[0])
          }}
        >
          <input aria-label="Name of the page" placeholder="Where to?" value={text} onChange={(e) => setText(e.target.value)} autoFocus />
          {found.slice(0, 8).map(([key, label], i) => (
            <button key={key} type="button" className="plain" data-first={i === 0} onClick={() => go(key)}>
              {label}
            </button>
          ))}
          {found.length === 0 && <p className="muted">No page has this name.</p>}
        </form>
      </dialog>
    </>
  )
}
