import { expect, test, type Page } from '@playwright/test'
import { open, openAsOwner } from './helpers'

// The pages run with the headers of ops/Caddyfile (see vite.config.ts). Nothing that a page needs may be missing there.

/** Collects what the browser refused. */
async function watch(page: Page) {
  const refused: string[] = []
  await page.exposeFunction('refused', (what: string) => refused.push(what))
  await page.addInitScript(() =>
    document.addEventListener('securitypolicyviolation', (e) => (window as never as { refused: (w: string) => void }).refused(`${e.violatedDirective}: ${e.blockedURI}`)),
  )
  return refused
}

test('no page needs more than the headers allow', async ({ browser }) => {
  const page = await openAsOwner(browser)
  const refused = await watch(page)
  await page.goto('/')
  await expect(page.getByRole('main')).toBeVisible()
  await page.goto('/admin/')
  for (const name of ['Labels', 'My deliveries', 'Books', 'Security', 'My account', 'Orders', 'Design']) await open(page, name)
  await expect(page.frameLocator('.studio iframe').getByRole('main')).toBeVisible()
  expect(refused).toEqual([])
})

test('maps and videos may come from outside, and nothing else', async ({ page }) => {
  const refused = await watch(page)
  await page.goto('/')
  const add = (kind: string, address: string) =>
    page.evaluate(([k, src]) => document.body.append(Object.assign(document.createElement(k!), { src })), [kind, address])
  await add('img', 'https://tile.openstreetmap.org/0/0/0.png')
  await add('iframe', 'https://www.youtube-nocookie.com/embed/abcdef')
  await add('iframe', 'https://player.vimeo.com/video/1234')
  await add('iframe', 'https://example.com/')
  await expect.poll(() => refused).toEqual([expect.stringContaining('https://example.com')])
})

test('a program that was smuggled into a page does not run, and nobody else can frame the shop', async ({ page, request }) => {
  const refused = await watch(page)
  await page.goto('/')
  await page.evaluate(() => {
    const picture = document.createElement('div')
    picture.innerHTML = '<img src="data:," onerror="document.title = \'stolen\'">'
    document.body.append(picture)
    const program = document.createElement('script')
    program.textContent = 'document.title = "stolen"'
    document.body.append(program)
  })
  await expect.poll(() => refused.length).toBeGreaterThanOrEqual(2)
  expect(await page.title()).not.toBe('stolen')
  expect((await request.get('/admin/')).headers()['content-security-policy']).toContain("frame-ancestors 'self'")
})
