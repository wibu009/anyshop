// Keeps the admin application in the browser, so a till can open it without a connection. It never touches /api: what
// was saved there would be old, and other people could see it.
const cacheName = 'anyshop-admin'
const page = '/admin/'
// Servers often say that an answer depends on who asks. For these files it does not.
const anyVersion = { ignoreVary: true }

/** Saves the page with everything it names, and forgets what an older version needed. */
async function save(response) {
  const html = await response.clone().text()
  const assets = [...html.matchAll(/(?:src|href)="(\/assets\/[^"]+)"/g)].map((match) => match[1])
  const cache = await caches.open(cacheName)
  // First the parts: a page without them would be worse than an old page.
  await Promise.all(assets.map(async (asset) => (await cache.match(asset, anyVersion)) ?? cache.add(asset)))
  // The styles name the fonts. A till should look the same without a connection.
  const styles = await Promise.all(assets.filter((asset) => asset.endsWith('.css')).map(async (asset) => (await cache.match(asset, anyVersion)).text()))
  const fonts = styles.flatMap((css) => [...css.matchAll(/url\(["']?(\/assets\/[^"')]+\.woff2)/g)].map((match) => match[1]))
  await Promise.all(fonts.map(async (font) => (await cache.match(font, anyVersion)) ?? cache.add(font)))
  await cache.put(page, response)
  for (const request of await cache.keys()) {
    const { pathname } = new URL(request.url)
    if (pathname !== page && !assets.includes(pathname) && !fonts.includes(pathname)) await cache.delete(request, anyVersion)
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
    event.respondWith(
      fetch(request).then(
        (response) => {
          if (response.ok) event.waitUntil(save(response.clone()).catch(() => undefined))
          return response
        },
        async () => (await caches.match(page, anyVersion)) ?? Response.error(),
      ),
    )
  } else if (url.pathname.startsWith('/assets/')) {
    // Their names change with their content, so a saved one is never old.
    event.respondWith(
      caches.match(request, anyVersion).then(
        (saved) =>
          saved ??
          fetch(request).then((response) => {
            if (response.ok) {
              const copy = response.clone()
              event.waitUntil(caches.open(cacheName).then((cache) => cache.put(request, copy)))
            }
            return response
          }),
      ),
    )
  }
})
