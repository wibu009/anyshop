import { expect, test } from '@playwright/test'
import { open, openShift, openWebShop, publishType, sandbox, signIn } from './helpers'

// The milestone 39 acceptance check in docs/ROADMAP.md. The server tests in Orders/PriceTests have the edge cases.

test('resellers, large orders and another location have their own prices', async ({ page, browser }) => {
  test.setTimeout(180_000)
  const id = Date.now().toString(36)
  const [type, shirt, group] = [`AI - Shirts ${id}`, `AI - Shirt ${id}`, `AI - Resellers ${id}`]
  const [customer, phone] = [`Minh ${id}`, `09${String(Date.now()).slice(-8)}`]
  await openWebShop(browser)
  await publishType(browser, type)
  await signIn(page)
  await openShift(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string }[]
  const locationId = ((await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]).find((l) => l.name === sandbox)!.id
  const product = (await (await page.request.post('/api/products', { data: { productTypeId: types.find((x) => x.name === type)!.id, name: shirt, sku: `AI-S-${id}`, price: '100000', attributes: { author: 'Mai' }, options: {} } })).json()) as { id: string; variants: { id: string }[] }
  expect((await page.request.post('/api/goods-receipts', { data: { id: crypto.randomUUID(), locationId, lines: [{ variantId: product.variants[0]!.id, quantity: '50', unitCost: '40000' }] } })).status()).toBe(201)

  await page.reload()
  await open(page, 'Groups of customers')
  await page.getByLabel('Name, such as resellers').fill(group)
  await page.getByLabel('Pays less for everything, in percent').fill('10')
  await page.getByRole('button', { name: 'Save the group' }).click()
  await expect(page.getByRole('row', { name: new RegExp(group) })).toContainText('10%')
  await page.getByRole('main').screenshot({ path: `${test.info().outputDir}/groups.png` })
  await open(page, 'Customers')
  const form = page.getByRole('group', { name: 'New customer' })
  await form.getByLabel('Name').fill(customer)
  await form.getByLabel('Phone number').fill(phone)
  await form.getByLabel('Pays the prices of').selectOption({ label: group })
  await form.getByRole('button', { name: 'Add the customer' }).click()
  await expect(page.getByRole('link', { name: customer })).toBeVisible()

  // Three prices for one shirt.
  await page.goto(`/admin/#/products/${product.id}`)
  const prices = page.getByRole('form', { name: 'Other prices' })
  for (const [index, [who, from, price]] of ([['Everybody who buys more', '10', '90000'], [group, '', '85000'], [`At the counter of ${sandbox}`, '', '120000']] as const).entries()) {
    await prices.getByRole('button', { name: 'Add a price' }).click()
    await prices.getByLabel('For whom').nth(index).selectOption({ label: who })
    if (from) await prices.getByLabel('From how many').nth(index).fill(from)
    await prices.getByLabel(/^Price/).nth(index).fill(price)
  }
  await prices.screenshot({ path: `${test.info().outputDir}/prices.png` })
  await prices.getByRole('button', { name: 'Save the prices' }).click()
  await expect(prices.getByText('Saved.')).toBeVisible()
  await page.reload()
  await expect(prices.getByLabel('For whom')).toHaveCount(3)

  // The counter of this location asks for more, except from a reseller.
  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('searchbox', { name: 'Find a product to tap' }).fill(shirt)
  const tile = page.getByRole('region', { name: 'Products to tap' }).getByRole('button', { name: shirt })
  await expect(tile).toContainText('120,000')
  await tile.click()
  const slip = page.getByRole('complementary')
  await expect(slip.getByText('120,000').first()).toBeVisible()
  await page.getByRole('button', { name: 'Add a customer' }).click()
  await page.getByLabel(/^Customer: a part of the name/).fill(customer)
  await page.getByRole('button', { name: new RegExp(customer) }).click()
  await expect(slip.getByText(group)).toBeVisible()
  await expect(slip.getByText('85,000').first()).toBeVisible()
  await page.getByRole('main').screenshot({ path: `${test.info().outputDir}/sell.png` })
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByRole('status').getByRole('link', { name: /^C-/ })).toBeVisible()

  // An order by phone has the prices of whoever calls, as soon as the number is there.
  await open(page, 'Write down an order')
  await page.getByLabel('Find a product to tap').fill(shirt)
  await page.getByRole('region', { name: 'Products to tap' }).getByRole('button', { name: shirt }).click()
  await page.getByLabel('Where the order came from').selectOption('Phone')
  await page.getByLabel('How the customer gets it').selectOption('Pick up')
  await expect(page.getByRole('button', { name: /^Save the order for .*100,000/ })).toBeVisible()
  await page.getByLabel('Name', { exact: true }).fill(customer)
  await page.getByLabel('Phone number').fill(phone)
  await page.getByRole('button', { name: /^Save the order for .*85,000/ }).click()
  await expect(page.getByRole('status').getByRole('link', { name: /^W-/ })).toBeVisible()

  // The label for this shelf says what the counter asks for.
  await page.goto(`/admin/#/labels/${product.variants[0]!.id}~1`)
  const label = page.getByRole('region', { name: 'AnyShop' })
  const choice = page.getByLabel('Prices of')
  if (await choice.waitFor({ timeout: 5_000 }).then(() => true, () => false)) await choice.selectOption({ label: sandbox })
  await expect(label).toContainText('120,000')

  // The web shop has the normal price, and says what ten of them cost.
  const slug = ((await (await page.request.get('/api/products')).json()) as { id: string; slug: string }[]).find((p) => p.id === product.id)!.slug
  const visitor = await (await browser.newContext({ viewport: { width: 390, height: 800 } })).newPage()
  await visitor.goto(`/product/${slug}`)
  await expect(visitor.getByText(/^From 10: 90,000/)).toBeVisible()
  await visitor.getByRole('main').screenshot({ path: `${test.info().outputDir}/web.png` })
  await visitor.getByLabel('Quantity').selectOption('10')
  await visitor.getByRole('button', { name: 'Add to cart' }).click()
  await visitor.goto('/cart')
  await expect(visitor.getByText('900,000').first()).toBeVisible()
  await visitor.context().close()
})
