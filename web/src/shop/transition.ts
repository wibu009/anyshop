const name = 'product-picture'
let hasPicture = false

/** The picture of a card flies to its place on the page of the product. Call it right before the page changes. */
export function prepareTransition(picture: Element | null) {
  // Only one thing on a page can have the name.
  for (const old of document.querySelectorAll<HTMLElement>('.main-picture .picture')) old.style.viewTransitionName = 'none'
  if (picture instanceof HTMLElement) picture.style.viewTransitionName = name
  hasPicture = picture !== null
}

/** Changes the page with a short fade, where the browser and the visitor want it. */
export function changePage(change: () => void) {
  const shop = document.querySelector<HTMLElement>('.shop')
  const isQuiet = !shop || shop.dataset.motion === 'none' || matchMedia('(prefers-reduced-motion: reduce)').matches
  if (isQuiet || !('startViewTransition' in document)) return change()
  document.documentElement.dataset.flies = String(hasPicture)
  hasPicture = false
  const transition = document.startViewTransition(change)
  // A second click during the fade skips it. That is no error.
  transition.ready.catch(() => undefined)
  transition.finished.catch(() => undefined)
}
