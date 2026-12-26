import { expect, test, type Page } from '@playwright/test'
import { carriers, owner } from '../playwright.config'
import { confirmWithPassword, open, openAsOwner, openShift, openWebShop, publishType, sandbox, signIn } from './helpers'

// The milestone 41 acceptance check in docs/ROADMAP.md, against the simulator. The server tests in Online/MarketplaceTests also have TikTok Shop.

const market = (page: Page) => page.locator('#shopee')

test('a shop at Shopee sells the same pieces', async ({ page, browser }) => {
  test.setTimeout(240_000)
  const id = Date.now().toString(36)
  const [type, lamp, sku] = [`AI - Lamps ${id}`, `AI - Lamp ${id}`, `AI-L-${id}`.toUpperCase()]
  await openWebShop(browser)
  await publishType(browser, type)
  await signIn(page)
  await openShift(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string }[]
  const locationId = ((await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]).find((l) => l.name === sandbox)!.id
  const product = (await (await page.request.post('/api/products', { data: { productTypeId: types.find((x) => x.name === type)!.id, name: lamp, sku, price: '100000', attributes: { author: 'Mai' }, options: {} } })).json()) as { variants: { id: string }[] }
  const variantId = product.variants[0]!.id
  expect((await page.request.post('/api/goods-receipts', { data: { id: crypto.randomUUID(), locationId, lines: [{ variantId, quantity: '5', unitCost: '40000' }] } })).status()).toBe(201)

  // The same lamp is offered at the marketplace, and something that nobody knows here.
  const shopee = await (await browser.newContext()).newPage()
  const offer = async (title: string, code: string) => {
    await shopee.goto(`${carriers}/markets`)
    await market(shopee).getByPlaceholder('Title').fill(title)
    await market(shopee).getByPlaceholder('SKU').fill(code)
    await market(shopee).getByRole('button', { name: 'Offer it' }).click()
    await expect(market(shopee).getByRole('button', { name: `Buy ${title}` })).toBeVisible()
  }
  const stock = (title: string) => market(shopee).locator('p').filter({ has: shopee.getByRole('button', { name: `Buy ${title}` }) }).locator('strong')
  await offer('Lamp', sku)
  await offer('Night light', 'UNKNOWN')

  // The owner enters the key, agrees at the marketplace and is back.
  const boss = await openAsOwner(browser)
  await open(boss, 'Marketplaces')
  const form = boss.locator('section').filter({ has: boss.getByRole('heading', { name: 'Connect Shopee' }) })
  await form.getByLabel('Which system').selectOption('Practice')
  await form.getByLabel('Number of the app').fill('1000123')
  await form.getByLabel('Key of the app').fill('practice-partner-key')
  await boss.getByRole('main').screenshot({ path: `${test.info().outputDir}/connect.png` })
  await form.getByRole('button', { name: 'Go to Shopee and agree' }).click()
  await confirmWithPassword(boss, owner.password)
  const card = boss.getByRole('region', { name: 'Practice shop' })
  await expect(card).toContainText('2 listings, 1 of them unknown here.', { timeout: 30_000 })
  // The code is gone from the address.
  expect(boss.url()).not.toContain('code=')
  await expect(async () => {
    await shopee.reload()
    await expect(stock('Lamp')).toHaveText('5', { timeout: 500 })
  }).toPass({ timeout: 20_000 })

  // Somebody buys the lamp there, and the other thing, which needs a person here.
  const again = async () => card.getByRole('button', { name: 'Ask again now' }).click()
  await market(shopee).getByRole('button', { name: 'Buy Lamp' }).click()
  await market(shopee).getByRole('button', { name: 'Buy Night light' }).click()
  await again()
  await expect(card.getByText('Nobody has said yet which product "Night light" is.')).toBeVisible({ timeout: 30_000 })
  await card.getByRole('button', { name: 'Show the listings' }).click()
  await card.getByRole('row', { name: /Night light/ }).getByText('Change').click()
  await card.getByLabel('Which product is Night light?').fill(lamp)
  await boss.getByRole('main').screenshot({ path: `${test.info().outputDir}/help.png` })
  await card.getByRole('button', { name: new RegExp(sku) }).click()
  await expect(card.getByText('Nobody has said yet')).toBeHidden({ timeout: 30_000 })

  // Both are orders of this shop, and people decide nothing about them here.
  await open(page, 'Online orders')
  const rows = page.getByRole('row').filter({ hasText: 'Shopee' })
  await expect(rows).toHaveCount(2)
  await rows.last().getByRole('link').first().click()
  await expect(page.getByText('Pack it and print its label there.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Cancel the order' })).toBeHidden()
  await page.getByRole('main').screenshot({ path: `${test.info().outputDir}/order.png` })
  await expect(async () => {
    await shopee.reload()
    await expect(stock('Lamp')).toHaveText('3', { timeout: 500 })
  }).toPass({ timeout: 20_000 })

  // The carrier has the first one, and the customer keeps it.
  const first = market(shopee).locator('form').filter({ hasText: 'now:' }).last()
  await first.getByRole('button', { name: 'SHIPPED' }).click()
  await again()
  await expect(async () => {
    await page.reload()
    await expect(page.getByText('On the way').first()).toBeVisible({ timeout: 1000 })
  }).toPass({ timeout: 30_000 })
  await first.getByRole('button', { name: 'COMPLETED' }).click()
  await again()
  await expect(async () => {
    await page.reload()
    await expect(page.getByText('Delivered').first()).toBeVisible({ timeout: 1000 })
  }).toPass({ timeout: 30_000 })
  await open(boss, 'Money from carriers')
  await expect(boss.getByRole('main')).toContainText('Shopee')
  await expect(boss.getByRole('main')).toContainText('100,000')

  // The other checks count on a shop without a marketplace.
  await open(boss, 'Marketplaces')
  boss.on('dialog', (question) => void question.accept())
  await card.getByRole('button', { name: 'Disconnect' }).click()
  await expect(card).toBeHidden()
})
