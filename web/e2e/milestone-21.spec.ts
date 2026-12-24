import { expect, test } from '@playwright/test'
import { approveAndPublish, open, openAsOwner, openShift, publishType, sandbox, signIn } from './helpers'

// The milestone 21 acceptance check in docs/ROADMAP.md. Who may see what, dates, and messages of carriers are in the server
// tests, in Online/DeliveryTrackingTests.

const tile = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8/5+hHgAHggJ/PchI7wAAAABJRU5ErkJggg==', 'base64')

test('a customer follows an order from the shop to the door', async ({ page, browser }) => {
  test.slow()
  const id = Date.now().toString(36)
  const name = `AI - Cake ${id}`
  await publishType(browser, name)
  const boss = await openAsOwner(browser)
  await open(boss, 'Web shop')
  await boss.getByRole('button', { name: sandbox }).click()
  await expect(boss.getByRole('button', { name: sandbox })).toHaveAttribute('aria-pressed', 'true')
  const start = boss.getByRole('button', { name: 'Open the web shop' })
  if (await start.isVisible()) {
    await start.click()
    await approveAndPublish(boss)
  }
  await signIn(page)
  await openShift(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]
  const type = types.find((x) => x.name === name)!
  const product = (await (
    await page.request.post('/api/products', {
      data: { productTypeId: type.id, name, sku: `CAKE-${id}`, price: '60000', attributes: Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI'])), options: {} },
    })
  ).json()) as { id: string; variants: { id: string }[] }
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  await page.request.post('/api/goods-receipts', {
    data: { id: crypto.randomUUID(), locationId: locations.find((l) => l.name === sandbox)!.id, lines: [{ variantId: product.variants[0]!.id, quantity: '5', unitCost: '4000' }] },
  })
  await page.goto(`/admin/#/products/${product.id}`)
  await page.getByLabel('Show it in the web shop').check()
  await page.getByRole('button', { name: 'Save product' }).click()
  const address = (await page.getByRole('link', { name: 'Look at it' }).getAttribute('href'))!

  // The customer knows the day before ordering.
  const customer = await (await browser.newContext({ permissions: ['geolocation'], geolocation: { latitude: 21.0, longitude: 105.8 }, viewport: { width: 390, height: 844 } })).newPage()
  await customer.route('https://tile.openstreetmap.org/**', (route) => route.fulfill({ body: tile, contentType: 'image/png' }))
  await customer.goto(address)
  await customer.getByRole('button', { name: 'Add to cart' }).click()
  await customer.goto('/checkout')
  await expect(customer.getByText('Arrives', { exact: true })).toBeVisible()
  await customer.getByLabel('Name', { exact: true }).fill('Lan')
  await customer.getByLabel('Phone number').fill(`09${String(Date.now()).slice(-8)}`)
  await customer.getByLabel('Address').fill('1 Test Street')
  await customer.getByRole('button', { name: /^Order/ }).click()
  await expect(customer.getByRole('heading', { name: 'Thank you! We have your order' })).toBeVisible()
  const journey = customer.getByRole('list', { name: 'The way of the order' })
  await expect(journey.getByRole('listitem')).toHaveCount(1)
  await customer.getByRole('button', { name: 'Show it on a map' }).click()
  await customer.getByRole('button', { name: 'I am at the door now' }).click()
  await customer.getByRole('button', { name: 'Save the door' }).click()
  await expect(customer.getByText('We know where your door is.')).toBeVisible()

  // The shop packs it and tells the customer, and then somebody of the shop takes it along.
  await open(page, 'Online orders')
  await page.getByRole('row').filter({ hasText: 'Lan' }).first().getByRole('link').click()
  await page.getByText('Tell the customer how far it is').click()
  await page.getByLabel('Words for the customer (optional)').fill('With a candle')
  await page.getByRole('button', { name: 'Tell the customer' }).click()
  await expect(page.getByRole('list', { name: 'The way of the order' })).toContainText('With a candle')
  const number = (await page.getByRole('heading', { name: /^Order W/ }).textContent())!.replace('Order ', '')
  await page.getByLabel('Who brings it').selectOption({ label: (await page.getByLabel('Who brings it').getByRole('option').allTextContents()).find((x) => x.startsWith('ai.owner') || x.startsWith('AI'))! })
  await page.getByRole('button', { name: 'The goods are packed, and this person brings them' }).click()
  await expect(page.getByRole('heading', { name: 'Our own delivery' })).toBeVisible()

  await page.context().grantPermissions(['geolocation'])
  await page.context().setGeolocation({ latitude: 21.02, longitude: 105.8 })
  await page.route('https://tile.openstreetmap.org/**', (route) => route.fulfill({ body: tile, contentType: 'image/png' }))
  await open(page, 'My deliveries')
  const card = page.getByRole('region', { name: `Order ${number}` })
  await expect(card).toContainText('1 Test Street')
  await card.getByRole('button', { name: 'Drive to this customer' }).click()
  await expect(card.getByText(/^Last sent/)).toBeVisible()

  // Now the customer sees the goods come nearer.
  await customer.reload()
  await expect(customer.getByText('Your order is about 2.2 km away.')).toBeVisible()
  await expect(customer.getByRole('region', { name: 'Map with your order' }).getByTitle('Your order')).toBeVisible()
  await expect(journey).toContainText('On the way to the door')
  expect(await customer.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)

  page.once('dialog', (dialog) => void dialog.accept())
  await card.getByRole('button', { name: 'Delivered', exact: true }).click()
  await expect(card).toHaveCount(0)
  await customer.reload()
  await expect(customer.getByRole('heading', { name: 'Everything is done' })).toBeVisible()
  await expect(customer.getByText(/away\.$/)).toHaveCount(0)
  await expect(journey.getByRole('listitem').first()).toContainText('Delivered')

  // The cash goes into the drawer, not to the bank.
  await open(page, 'Money from carriers')
  await page.getByLabel(`Payout covers ${number}`).check()
  await expect(page.getByLabel('Where the money is now').getByRole('option', { selected: true })).toContainText(sandbox)
  await page.getByLabel('What arrived at the shop').fill('60000')
  await page.getByRole('button', { name: 'Record the payout' }).click()
  await expect(page.getByText('The payout is recorded.')).toBeVisible()
})
