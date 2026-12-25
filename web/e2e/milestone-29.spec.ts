import { expect, test } from '@playwright/test'
import { approveAndPublish, open, openAsOwner, openShift, openWebShop, publishType, sandbox, signIn } from './helpers'

// The part of the milestone 29 acceptance check in docs/ROADMAP.md about codes. Limits, wrong codes and many people at
// once are in the server tests, in Orders/CouponTests.

test('a code from a template works in the web shop and at the counter', async ({ page, browser }) => {
  test.setTimeout(150_000)
  const id = Date.now().toString(36)
  const name = `AI - Cup ${id}`
  const code = `CUP-${id}`.toUpperCase()
  await openWebShop(browser)
  await publishType(browser, name)
  await signIn(page)
  await openShift(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]
  const type = types.find((x) => x.name === name)!
  const product = (await (
    await page.request.post('/api/products', {
      data: { productTypeId: type.id, name, sku: `CUP-${id}`, price: '60000', attributes: Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI'])), options: {} },
    })
  ).json()) as { variants: { id: string }[] }
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  await page.request.post('/api/goods-receipts', {
    data: { id: crypto.randomUUID(), locationId: locations.find((l) => l.name === sandbox)!.id, lines: [{ variantId: product.variants[0]!.id, quantity: '5', unitCost: '4000' }] },
  })

  // The AI account prepares it, and a person publishes it. Only for its own goods, because other tests sell here, too.
  await open(page, 'Shop rules')
  await page.getByRole('button', { name: /^Discount code/ }).click()
  await page.getByLabel('Name. Customers read it on the receipt.').fill(`AI - Welcome ${id}`)
  await page.getByLabel('Code. Empty means everybody.').fill(code.toLowerCase())
  await page.getByLabel('Orders in total').fill('2')
  await page.getByLabel('Orders of one customer').fill('')
  await page.getByLabel('Goods that get cheaper', { exact: true }).selectOption({ label: name })
  await expect(page.getByLabel('Try it')).toContainText(`with the code ${code}, for 2 orders: 10% off “${name}”`)
  await page.getByRole('button', { name: 'Save as draft' }).click()
  await expect(page.getByRole('heading', { name: /^New: Rule/ })).toBeVisible()
  const boss = await openAsOwner(browser)
  await boss.goto(page.url())
  await approveAndPublish(boss)

  const customer = await (await browser.newContext()).newPage()
  await customer.goto(`/products?search=${encodeURIComponent(name)}`)
  await customer.getByRole('link', { name: new RegExp(name) }).first().click()
  await customer.getByRole('button', { name: /cart/i }).last().click()
  await customer.goto('/cart')
  await customer.getByText('I have a code').click()
  await customer.getByLabel('Code', { exact: true }).fill('WRONG-ONE')
  await customer.getByLabel('Code', { exact: true }).press('Enter')
  await expect(customer.getByText('There is no such code. Check how it is written.')).toBeVisible()
  await expect(customer.getByRole('button', { name: 'Order now' })).toBeDisabled()
  await customer.getByRole('button', { name: 'Remove the code' }).click()
  await customer.getByText('I have a code').click()
  await customer.getByLabel('Code', { exact: true }).fill(code.toLowerCase())
  // Whoever forgets the button gets it, too.
  await customer.getByRole('heading', { name: 'Cart' }).click()
  await expect(customer.getByText(`AI - Welcome ${id}, already taken off`)).toBeVisible()
  // The checkout knows it, too.
  await customer.getByRole('link', { name: 'Order now' }).click()
  await customer.getByRole('radio', { name: /^Pick up/ }).check()
  await customer.getByLabel('Name', { exact: true }).fill('Lan')
  await customer.getByLabel('Phone number').fill(`09${String(Date.now()).slice(-8)}`)
  await expect(customer.locator('.totals .sum')).toContainText('54,000')
  await customer.getByRole('button', { name: 'Order now' }).click()
  await expect(customer.getByRole('heading', { name: 'Thank you! We have your order' })).toBeVisible()

  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByLabel('Find a product to tap').fill(name)
  await page.locator('.tile').click()
  await expect(page.getByText('Total: 60,000 VND')).toBeVisible()
  await page.getByText('I have a code').click()
  await page.getByLabel('Code', { exact: true }).fill(code)
  await page.getByLabel('Code', { exact: true }).press('Enter')
  await expect(page.getByText('Total: 54,000 VND')).toBeVisible()
  // The sale waits with its code, and the next customer has none.
  await page.getByRole('button', { name: 'Hold this sale' }).click()
  await page.locator('.tile').click()
  await expect(page.getByText('Total: 60,000 VND')).toBeVisible()
  await page.getByRole('button', { name: `Remove ${name}` }).click()
  await page.getByRole('button', { name: `Go on with ${name}` }).click()
  await expect(page.getByText('Total: 54,000 VND')).toBeVisible()
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText('Sold.')).toBeVisible()

  // Both uses are gone, and the next customer begins without a code.
  await page.locator('.tile').click()
  await expect(page.getByText('Total: 60,000 VND')).toBeVisible()
  await page.getByText('I have a code').click()
  await page.getByLabel('Code', { exact: true }).fill(code)
  await page.getByLabel('Code', { exact: true }).press('Enter')
  await expect(page.getByText('This code was used as often as it can be.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Take cash and complete sale' })).toBeDisabled()
  await open(page, 'Shop rules')
  await expect(page.getByText('Used 2 times')).toBeVisible()
})
