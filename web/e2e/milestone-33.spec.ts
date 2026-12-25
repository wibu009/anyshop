import { expect, test } from '@playwright/test'
import { openWebShop, publishType, sandbox, signIn } from './helpers'

// The milestone 33 acceptance check in docs/ROADMAP.md. Most apps in which people share links run no scripts, so the first
// part reads the document as it comes from the web server.

test('a shared product shows its name and price, and search engines find it', async ({ page, browser }) => {
  test.setTimeout(120_000)
  const id = Date.now().toString(36)
  const name = `AI - Lamp ${id}`
  const shopName = await openWebShop(browser)
  await publishType(browser, name)
  await signIn(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]
  const type = types.find((x) => x.name === name)!
  const product = (await (
    await page.request.post('/api/products', {
      data: { productTypeId: type.id, name, sku: `LAMP-${id}`, price: '60000', attributes: Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI'])), options: {} },
    })
  ).json()) as { id: string; slug: string; variants: { id: string }[] }
  const saved = await page.request.put(`/api/products/${product.id}`, { data: { name, description: 'A **warm** light for "late" readers.', isOnline: true, imageIds: [] } })
  expect(saved.status()).toBe(200)
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  await page.request.post('/api/goods-receipts', {
    data: { id: crypto.randomUUID(), locationId: locations.find((l) => l.name === sandbox)!.id, lines: [{ variantId: product.variants[0]!.id, quantity: '3', unitCost: '4000' }] },
  })

  const visitor = await (await browser.newContext()).newPage()
  const read = async (path: string) => (await visitor.request.get(path, { headers: { Accept: 'text/html' } })).text()
  const path = `/product/${product.slug}`
  const html = await read(path)
  expect(html).toContain(`<title>${name} – ${shopName}</title>`)
  expect(html).toContain('content="A warm light for &quot;late&quot; readers."')
  expect(html).toContain('"price":"60000"')
  expect(await read('/cart')).toContain('noindex')
  expect(await read('/sitemap.xml')).toContain(`${path}</loc>`)
  expect(await read('/robots.txt')).toContain('Sitemap: ')

  // In a browser, the first page has one title, and the next page keeps nothing of it.
  const problems: string[] = []
  visitor.on('console', (message) => message.type() === 'error' && problems.push(message.text()))
  await visitor.goto(path)
  await expect(visitor.getByRole('heading', { name })).toBeVisible()
  await expect(visitor).toHaveTitle(`${name} – ${shopName}`)
  await expect(visitor.locator('title')).toHaveCount(1)
  await expect(visitor.locator('meta[name=description]')).toHaveCount(1)
  await expect(visitor.locator('meta[name=description]')).toHaveAttribute('content', 'A warm light for "late" readers.')
  await expect(visitor.locator('link[rel=canonical]')).toHaveAttribute('href', new RegExp(`${path}$`))
  await visitor.getByRole('link', { name: /cart/i }).first().click()
  await expect(visitor).toHaveURL(/\/cart$/)
  await expect(visitor.locator('link[rel=canonical]')).toHaveCount(0)
  expect(problems).toEqual([])
  await visitor.context().close()
})
