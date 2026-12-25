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
  await boss.getByLabel(/^Tables pay at the end/).selectOption('true')
  await boss.getByLabel(/^Tables(?! pay)/).fill('Fish table')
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
  const typed = slip.getByLabel(`Quantity of ${name}, 2`)
  await expect(typed).toBeFocused()
  await page.keyboard.type('0,1', { delay: 120 })
  // The next bag is scanned while the field still has the focus. A scanner is a very fast keyboard.
  await page.waitForTimeout(150)
  await page.keyboard.type(label(sku, 1000))
  await page.keyboard.press('Enter')
  await expect(slip.getByLabel(`Quantity of ${name}, 3`)).toHaveValue('1')
  await expect(typed).toHaveValue('0,1')
  await expect(typed).not.toBeFocused()
  await slip.getByRole('button', { name: `Remove ${name}, 3` }).click()
  // One thousand is not one.
  await typed.fill('1,000')
  await expect(page.getByText(/Write numbers without a sign for thousands/)).toBeVisible()
  await typed.fill('0,1')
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

  // A table orders by weight and pays for all of it.
  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  const tables = page.getByRole('group', { name: 'Tables' })
  await tables.getByRole('button', { name: 'Fish table' }).click()
  await scan.fill(label(sku, 400))
  await scan.press('Enter')
  await expect(slip.getByLabel(`Quantity of ${name}`)).toHaveValue('0.4')
  await page.getByRole('button', { name: 'Write down for Fish table' }).click()
  await expect(tables.getByRole('button', { name: 'Fish table' })).toContainText('18,000')
  await expect(page.getByRole('list', { name: 'Ordered by Fish table' })).toContainText('0.4 kg')
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText('18,000 VND in cash.')).toBeVisible()

  // Goods come back from the way, and a part is missing. Nothing is written off before somebody says so.
  const locations = (await (await page.request.get('/api/stock-transfers/places')).json()) as { id: string; name: string }[]
  const here = locations.find((l) => l.name === sandbox)!
  const sent = await page.request.post('/api/stock-transfers', { data: { id: crypto.randomUUID(), fromId: here.id, toId: locations.find((l) => l.id !== here.id)!.id, lines: [{ variantId: product.variants[0]!.id, quantity: '0.5' }] } })
  expect(sent.status()).toBe(201)
  await open(page, 'Move goods')
  const card = page.getByRole('region').filter({ hasText: name })
  await card.getByLabel(`How many of ${name} arrived`).fill('0,3')
  const question = page.waitForEvent('dialog')
  const back = card.getByRole('button', { name: /back/i }).click()
  const dialog = await question
  expect(dialog.message()).toContain('Something is missing')
  await dialog.accept()
  await back
  await expect(page.getByText(`Lost: 0.2 × ${name}`)).toBeVisible()

  const visitor = await (await browser.newContext()).newPage()
  await visitor.goto(`/product/${product.slug}`)
  await expect(visitor.getByText('/ kg').first()).toBeVisible()
  const amount = visitor.getByLabel('Quantity in kg')
  await amount.fill('some')
  await visitor.getByRole('button', { name: 'Add to cart' }).click()
  await expect(amount).toHaveValue('some')
  await expect(visitor.getByText('It is in your cart.')).toBeHidden()
  await amount.fill('0,25')
  await visitor.getByRole('button', { name: 'Add to cart' }).click()
  await visitor.goto('/cart')
  await expect(visitor.getByText('11,250').first()).toBeVisible()
  await visitor.context().close()

  // Somebody calls and wants half a kilogram.
  await open(page, 'Write down an order')
  await page.getByLabel('Find a product to tap').fill(name)
  await page.getByRole('region', { name: 'Products to tap' }).getByRole('button', { name }).click()
  await page.getByRole('list', { name: 'Products of the order' }).getByLabel(`Quantity of ${name}`).fill('0,5')
  await page.getByLabel('Where the order came from').selectOption('Phone')
  await page.getByLabel('Name', { exact: true }).fill('Lan')
  await page.getByLabel('Phone number').fill(`09${String(Date.now()).slice(-8)}`)
  await page.getByLabel('How the customer gets it').selectOption('Pick up')
  await page.getByRole('button', { name: 'Save the order for 22,500' }).click()
  await expect(page.getByLabel(/^Send this link to the customer/)).toBeVisible()

  // The other checks share this shop.
  await open(boss, 'Shop settings')
  await boss.getByLabel(/^Labels of a scale begin with/).selectOption({ label: 'Off' })
  await boss.getByLabel(/^Tables pay at the end/).selectOption('false')
  await boss.getByRole('button', { name: 'Save as draft' }).click()
  await approveAndPublish(boss)
  await boss.context().close()
})
