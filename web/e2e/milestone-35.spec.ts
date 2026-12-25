import { expect, test } from '@playwright/test'
import { approveAndPublish, open, openAsOwner, openShift, openWebShop, sandbox, signIn } from './helpers'

// The milestone 35 acceptance check in docs/ROADMAP.md. The server tests in Orders/WeightTests have the edge cases.

/** 21, the product, the grams and the digit that follows from the others. */
const label = (product: string, grams: number) => {
  const code = `21${product}${String(grams).padStart(5, '0')}`
  const sum = [...code].reduce((total, digit, i) => total + Number(digit) * (i % 2 === 0 ? 1 : 3), 0)
  return `${code}${(10 - (sum % 10)) % 10}`
}

test('apples are weighed, sold with a label, taken back in part and bought in the web shop', async ({ page, browser }) => {
  test.setTimeout(180_000)
  const id = Date.now().toString(36)
  const name = `AI - Apples ${id}`
  const sku = String(Date.now() % 100_000).padStart(5, '0')
  await openWebShop(browser)
  const boss = await openAsOwner(browser)
  await open(boss, 'Product types')
  await boss.getByLabel('Type name').fill(name)
  await boss.getByLabel('Sold by').selectOption({ label: 'The kilogram, such as fruit' })
  await boss.getByRole('button', { name: 'Save as draft' }).click()
  await approveAndPublish(boss)
  await open(boss, 'Shop settings')
  await boss.getByLabel(/^Labels of a scale begin with/).selectOption({ label: '21' })
  await boss.getByRole('button', { name: 'Save as draft' }).click()
  await approveAndPublish(boss)

  await signIn(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string }[]
  const product = (await (await page.request.post('/api/products', { data: { productTypeId: types.find((x) => x.name === name)!.id, name, sku, price: '45000', attributes: {}, options: {} } })).json()) as { id: string; slug: string; variants: { id: string }[] }
  await page.request.put(`/api/products/${product.id}`, { data: { name, isOnline: true } })
  await open(page, 'Receive goods')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('combobox', { name: 'Product' }).selectOption({ label: `${name} (${sku})` })
  await page.getByLabel('Quantity').fill('2,5')
  await page.getByLabel('Cost per kg').fill('30000')
  await page.getByRole('button', { name: 'Receive', exact: true }).click()
  await expect(page.getByText('Goods received.')).toBeVisible()

  await openShift(page)
  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  const slip = page.getByRole('complementary', { name: 'Current sale' })
  const scan = page.getByLabel('Scan or type a barcode, SKU or serial number')
  await scan.fill(label(sku, 355))
  await scan.press('Enter')
  await expect(slip.getByLabel(`Quantity of ${name}`)).toHaveValue('0.355')
  await expect(slip.getByText('45,000 / kg')).toBeVisible()
  // A second bag is typed, because it has no label.
  await page.getByRole('searchbox', { name: 'Find a product to tap' }).fill(name)
  await page.getByRole('button', { name }).first().click()
  await slip.getByLabel(`Quantity of ${name}, 2`).fill('0,1')
  await expect(slip.getByText('20,475').first()).toBeVisible()
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await page.getByRole('status').getByRole('link', { name: 'Print the receipt' }).click()
  await expect(page.getByText('0.355 kg × 45,000 / kg')).toBeVisible()

  await open(page, 'Orders')
  await page.getByRole('link', { name: /^C-/ }).first().click()
  await page.getByRole('checkbox', { name: `Return ${name}` }).first().check()
  await page.getByLabel('How many, up to 0.355 kg').fill('0.055')
  await page.getByRole('button', { name: 'Take back and refund cash' }).click()
  await expect(page.getByText('0.055 kg returned')).toBeVisible()
  await open(page, 'Stock')
  await expect(page.getByRole('row').filter({ hasText: name }).getByText('2.1 kg').first()).toBeVisible()

  const visitor = await (await browser.newContext()).newPage()
  await visitor.goto(`/product/${product.slug}`)
  await expect(visitor.getByText('/ kg').first()).toBeVisible()
  await visitor.getByLabel('Quantity').fill('0,25')
  await visitor.getByRole('button', { name: 'Add to cart' }).click()
  await visitor.goto('/cart')
  await expect(visitor.getByText('11,250').first()).toBeVisible()
  await visitor.context().close()

  // The other checks share this shop.
  await open(boss, 'Shop settings')
  await boss.getByLabel(/^Labels of a scale begin with/).selectOption({ label: 'Off' })
  await boss.getByRole('button', { name: 'Save as draft' }).click()
  await approveAndPublish(boss)
  await boss.context().close()
})
