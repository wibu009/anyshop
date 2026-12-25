import { t } from '../shared/i18n/t'

/** What somebody does right on the page while designing. */
export type Edit =
  | { type: 'select-block'; block: number }
  | { type: 'block-action'; action: 'up' | 'down' | 'copy' | 'remove' | 'add'; block: number }
  /** The kind of the block, because another one may be at this place by now. */
  | { type: 'edit-text'; block: number; kind: string; field: string; value: string }
  /** While somebody writes on the page, nothing else may change it. */
  | { type: 'editing'; is: boolean }
  | { type: 'history'; go: 'undo' | 'redo' }

const signs = { up: 'M12 19V5M6 11l6-6 6 6', down: 'M12 5v14M6 13l6 6 6-6', copy: 'M9 9h11v11H9zM15 9V4H4v11h5', remove: 'M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13', add: 'M12 5v14M5 12h14' }
const sign = (name: keyof typeof signs) => `<svg viewBox="0 0 24 24"><path d="${signs[name]}"/></svg>`

const style = `
:host { all: initial; position: fixed; inset: 0; z-index: 2147483000; pointer-events: none; --blue: #2563eb; font: 600 13px/1 system-ui, sans-serif; }
.box { position: absolute; display: none; box-sizing: border-box; }
.hover { box-shadow: inset 0 0 0 2px color-mix(in srgb, var(--blue) 55%, transparent); }
.chosen { box-shadow: inset 0 0 0 2px var(--blue); }
.name { position: absolute; left: 0; top: 0; padding: 6px 9px; background: var(--blue); color: #fff; border-radius: 0 0 7px 0; }
.bar { position: absolute; right: 10px; top: 10px; display: flex; gap: 2px; padding: 4px; background: #17181a; border-radius: 10px; box-shadow: 0 6px 20px rgb(0 0 0 / .28); pointer-events: auto; }
button { all: unset; box-sizing: border-box; display: grid; place-items: center; width: 34px; height: 34px; border-radius: 7px; color: #fff; cursor: pointer; }
button:hover { background: #3a3c41; } button:focus-visible { outline: 2px solid #fff; outline-offset: -2px; } button[disabled] { opacity: .35; cursor: default; }
svg { width: 19px; height: 19px; fill: none; stroke: currentColor; stroke-width: 1.9; stroke-linecap: round; stroke-linejoin: round; }
.add { position: absolute; left: 50%; translate: -50% 0; background: var(--blue); border: 2px solid #fff; border-radius: 50%; pointer-events: auto; }
.add[hidden] { display: none; } .add:hover { background: #1d4ed8; } .add.before { top: -17px; } .add.after { bottom: -17px; }
`

const blockAt = (index: number) => {
  const block = document.querySelector<HTMLElement>(`.block[data-index="${index}"]`)
  // It may be there only for larger screens.
  return block && block.getClientRects().length > 0 ? block : null
}

/** Frames and buttons above the page. They live outside of it, so the look of the shop never changes them, and the other way round. */
export function startOverlay(send: (edit: Edit) => void) {
  const host = document.createElement('div')
  const root = host.attachShadow({ mode: 'open' })
  root.innerHTML = `<style>${style}</style><div class="box hover"><span class="name"></span></div><div class="box chosen"><span class="name"></span><button class="add before"></button><div class="bar"></div><button class="add after"></button></div>`
  document.body.append(host)
  const [hoverBox, chosenBox] = [root.querySelector<HTMLElement>('.hover')!, root.querySelector<HTMLElement>('.chosen')!]
  let names: Record<string, string> = {}
  let [chosen, hovered] = [undefined, undefined] as [number | undefined, number | undefined]
  let isEditing = false
  let isFull = false
  let written: { element: HTMLElement; end: () => void } | undefined

  const act = (button: HTMLButtonElement, name: keyof typeof signs, label: string, run: () => void) => {
    button.type = 'button'
    button.innerHTML = sign(name)
    button.title = label
    button.setAttribute('aria-label', label)
    button.addEventListener('click', run)
    return button
  }
  const doIt = (action: keyof typeof labels | 'add', after = 0) => {
    if (chosen === undefined) return
    send({ type: 'block-action', action, block: chosen + after })
    // The designer says which block is chosen now. Until then, another click would hit the wrong one.
    if (action !== 'add') chosen = undefined
  }
  const bar = root.querySelector('.bar')!
  const labels = { up: t('Up'), down: t('Down'), copy: t('Copy'), remove: t('Remove') }
  const buttons = Object.fromEntries(
    (Object.keys(labels) as (keyof typeof labels)[]).map((name) => {
      const button = act(document.createElement('button'), name, labels[name], () => doIt(name))
      bar.append(button)
      return [name, button]
    }),
  )
  act(root.querySelector('.before')!, 'add', t('Add a block above'), () => doIt('add'))
  act(root.querySelector('.after')!, 'add', t('Add a block below'), () => doIt('add', 1))

  const place = (box: HTMLElement, index: number | undefined) => {
    const block = index === undefined ? null : blockAt(index)
    box.style.display = block ? 'block' : 'none'
    if (!block) return
    const { left, top, width, height } = block.getBoundingClientRect()
    Object.assign(box.style, { left: `${left}px`, top: `${top}px`, width: `${width}px`, height: `${height}px` })
    box.querySelector('.name')!.textContent = names[block.dataset.type!] ?? ''
  }
  let frame = 0
  // Pictures load and blocks move, so the frames follow the page and do not wait for an event.
  const draw = () => {
    // Not every browser says that a text loses the cursor when it leaves the page.
    if (written && !written.element.isConnected) written.end()
    place(hoverBox, hovered === chosen ? undefined : hovered)
    place(chosenBox, isEditing ? undefined : chosen)
    if (chosen !== undefined) {
      const { top, bottom } = blockAt(chosen)?.getBoundingClientRect() ?? { top: 0, bottom: 0 }
      // The tools of a high block stay on the screen, below the menu that may stay there, too. Those of a block far away do not.
      const menu = document.querySelector('.shop-header')?.getBoundingClientRect().bottom ?? 0
      ;(bar as HTMLElement).style.top = `${Math.max(10, Math.max(0, menu) + 10 - top)}px`
      ;(bar as HTMLElement).style.visibility = bottom < menu + 60 || top > innerHeight ? 'hidden' : 'visible'
      ;(buttons.up as HTMLButtonElement).disabled = chosen === 0
      ;(buttons.down as HTMLButtonElement).disabled = !document.querySelector(`.block[data-index="${chosen + 1}"]`)
      ;(buttons.copy as HTMLButtonElement).disabled = isFull
      for (const plus of root.querySelectorAll<HTMLButtonElement>('.add')) plus.hidden = isFull
    }
    frame = requestAnimationFrame(draw)
  }
  draw()

  /** The text of the page itself becomes the field. React gets its old text back, and the new one with the next draft. */
  const edit = (element: HTMLElement, block: number) => {
    const before = element.textContent ?? ''
    const kind = element.closest<HTMLElement>('.block')!.dataset.type!
    try {
      element.contentEditable = 'plaintext-only'
    } catch {
      element.contentEditable = 'true'
    }
    isEditing = true
    send({ type: 'editing', is: true })
    element.focus()
    getSelection()?.selectAllChildren(element)
    let isCancelled = false
    const keys = (e: KeyboardEvent) => {
      e.stopPropagation()
      // The key belongs to the word that somebody is just putting together, for example with Telex.
      if (e.isComposing || e.keyCode === 229) return
      if (e.key === 'Escape') isCancelled = true
      if (e.key === 'Enter' || e.key === 'Escape') {
        e.preventDefault()
        element.blur()
      }
      // In a question, the space bar would open the answer.
      if (e.key === ' ' && element.closest('summary')) {
        e.preventDefault()
        document.execCommand('insertText', false, ' ')
      }
    }
    const end = () => {
      element.removeEventListener('keydown', keys)
      if (!written) return
      written = undefined
      const now = element.textContent ?? ''
      const after = now.replace(/\s+/g, ' ').trim()
      element.contentEditable = 'inherit'
      element.textContent = before
      isEditing = false
      if (!isCancelled && now !== before) send({ type: 'edit-text', block, kind, field: element.dataset.text!, value: after })
      send({ type: 'editing', is: false })
    }
    element.addEventListener('keydown', keys)
    element.addEventListener('blur', end, { once: true })
    written = { element, end }
  }

  const hover = (e: MouseEvent) => {
    const block = (e.target as Element).closest?.<HTMLElement>('.block')
    hovered = block ? Number(block.dataset.index) : undefined
  }
  const leave = () => (hovered = undefined)
  const click = (e: MouseEvent) => {
    const target = e.target as HTMLElement
    const block = target.closest<HTMLElement>('.block')
    if (target.isContentEditable) {
      // A click only sets the cursor. The link or the question around it stays as it is.
      if (target.closest('a, summary, button')) e.preventDefault()
      e.stopPropagation()
      return
    }
    if (!block) return
    const index = Number(block.dataset.index)
    const wasChosen = index === chosen
    // The menu of the shop leads to other pages. Inside of a block, a click is for the person who designs it.
    if (target.closest('a')) e.preventDefault()
    if (!wasChosen && target.closest('button, summary')) {
      e.preventDefault()
      e.stopPropagation()
    }
    const words = target.closest<HTMLElement>('[data-text]')
    if (wasChosen && words) {
      e.preventDefault()
      e.stopPropagation()
      edit(words, index)
      return
    }
    chosen = index
    send({ type: 'select-block', block: index })
  }
  const undo = (e: KeyboardEvent) => {
    if (isEditing || !(e.ctrlKey || e.metaKey) || e.key.toLowerCase() !== 'z' || (e.target as Element).matches?.('input, textarea')) return
    e.preventDefault()
    send({ type: 'history', go: e.shiftKey ? 'redo' : 'undo' })
  }
  document.addEventListener('keydown', undo)
  document.addEventListener('mousemove', hover)
  document.addEventListener('mouseleave', leave)
  document.addEventListener('click', click, true)
  return {
    names: (next: Record<string, string>, full: boolean) => void ([names, isFull] = [next, full]),
    choose(index: number | undefined) {
      const isNew = index !== chosen
      chosen = index
      const box = index === undefined ? undefined : blockAt(index)?.getBoundingClientRect()
      if (isNew && box && (box.top < 60 || box.top > innerHeight * 0.7)) blockAt(index!)!.scrollIntoView({ behavior: 'smooth', block: box.height > innerHeight ? 'start' : 'center' })
    },
    stop() {
      cancelAnimationFrame(frame)
      document.removeEventListener('keydown', undo)
      document.removeEventListener('mousemove', hover)
      document.removeEventListener('mouseleave', leave)
      document.removeEventListener('click', click, true)
      host.remove()
    },
  }
}
