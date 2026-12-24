// Keeps the admin application in the browser, so a till can open it without a connection. It never touches /api: what
// was saved there would be old, and other people could see it.
const cacheName = 'anyshop-admin'
const page = '/admin/'
// Servers often say that an answer depends on who asks. For these files it does not.
const anyVersion = { ignoreVary: true }

/** A line can be dead although the network looks fine. */
const patience = 4000

/** Some servers answer every unknown address with a page. Saved as a script, it would break the application for good. */
const isAsset = (response) => response.ok && !(response.headers.get('content-type') ?? '').includes('text/html')

async function load(cache, asset) {
  if (await cache.match(asset, anyVersion)) return
  const response = await fetch(asset)
  if (!isAsset(response)) throw new Error(`${asset} is not on the server yet.`)
  await cache.put(asset, response)
}

const named = (text, pattern) => [...text.matchAll(pattern)].map((match) => `/assets/${match[1]}`)

/** Saves scripts and styles, and the scripts that another one loads later, such as a language. */
async function loadAll(cache, assets, known = new Set()) {
  const fresh = assets.filter((asset) => !known.has(asset))
  fresh.forEach((asset) => known.add(asset))
  await Promise.all(
    fresh.map(async (asset) => {
      await load(cache, asset)
      if (!asset.endsWith('.js')) return
      const script = await (await cache.match(asset, anyVersion)).text()
      // Styles that come later are fonts for the designer. A till does not need them.
      // The same goes for maps, whose pictures need a connection anyway.
      await loadAll(cache, named(script, /["'`](?:\.\/|\/?assets\/)((?!leaflet)[^"'`/]+\.js)["'`]/g), known)
    }),
  )
  return [...known]
}

/** Saves the page with everything it names, and forgets what an older version needed. */
async function save(response) {
  if (!response.ok) throw new Error('The page is not available.')
  const html = await response.clone().text()
  const cache = await caches.open(cacheName)
  // First the parts: a page without them would be worse than an old page.
  const assets = await loadAll(cache, named(html, /(?:src|href)="\/assets\/([^"]+)"/g))
  // The styles name the fonts. A till should look the same without a connection.
  const styles = await Promise.all(assets.filter((asset) => asset.endsWith('.css')).map(async (asset) => (await cache.match(asset, anyVersion)).text()))
  const fonts = styles.flatMap((css) => named(css, /url\(["']?\/assets\/([^"')]+\.woff2)/g))
  await Promise.all(fonts.map((font) => load(cache, font)))
  await cache.put(page, response)
  for (const request of await cache.keys()) {
    const { pathname } = new URL(request.url)
    if (pathname !== page && !assets.includes(pathname) && !fonts.includes(pathname)) await cache.delete(request, anyVersion)
  }
}

/** The newest page if the server gives one, and the saved one otherwise. */
async function visit(event) {
  const saved = await caches.match(page, anyVersion)
  try {
    const response = await fetch(event.request, saved ? { signal: AbortSignal.timeout(patience) } : undefined)
    if (response.ok) event.waitUntil(save(response.clone()).catch(() => undefined))
    return response.status >= 500 && saved ? saved : response
  } catch {
    return saved ?? Response.error()
  }
}

self.addEventListener('install', (event) => {
  event.waitUntil(fetch(page, { cache: 'no-store' }).then(save).then(() => self.skipWaiting()))
})

self.addEventListener('activate', (event) => event.waitUntil(self.clients.claim()))

self.addEventListener('fetch', (event) => {
  const { request } = event
  const url = new URL(request.url)
  if (request.method !== 'GET' || url.origin !== self.location.origin) return
  if (request.mode === 'navigate' && url.pathname === page) {
    event.respondWith(visit(event))
  } else if (url.pathname.startsWith('/assets/')) {
    // Their names change with their content, so a saved one is never old.
    event.respondWith(
      caches.match(request, anyVersion).then(
        (saved) =>
          saved ??
          fetch(request).then((response) => {
            if (isAsset(response)) {
              const copy = response.clone()
              event.waitUntil(caches.open(cacheName).then((cache) => cache.put(request, copy)))
            }
            return response
          }),
      ),
    )
  }
})
