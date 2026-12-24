import { expect, test } from '@playwright/test'
import { approveAndPublish, open, openAsOwner, openShift, publishType, sandbox, signIn } from './helpers'

// The milestone 15 acceptance check in docs/ROADMAP.md: a shop makes its own rules without code.

test('rules from templates make a sale cheaper and ask the cashier first', async ({ browser, page }) => {
  test.slow()
  const id = Date.now().toString(36)
  const type = `AI - Wine ${id}`
  await publishType(browser, type)
  await signIn(page)
  await openShift(page)
  const kind = ((await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]).find((t) => t.name === type)!
  const locationId = ((await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]).find((l) => l.name === sandbox)!.id
  const attributes = Object.fromEntries(kind.attributes.filter((a) => a.required).map((a) => [a.key, 'AI']))
  const made = await page.request.post('/api/products', { data: { productTypeId: kind.id, name: `AI - Bottle ${id}`, sku: `WINE-${id}`, price: '100000', attributes, options: {} } })
  const variantId = ((await made.json()) as { variants: { id: string }[] }).variants[0]!.id
  await page.request.post('/api/goods-receipts', { data: { id: crypto.randomUUID(), locationId, lines: [{ variantId, quantity: '9', unitCost: '50000' }] } })

  // The AI account prepares both. Only for its own goods, because other tests sell in the same shop.
  const boss = await openAsOwner(browser)
  for (const [template, name, goods] of [['Buy 2, get 1 free', `AI - Three for two ${id}`, 'Goods that get cheaper'], ['Check the age', `AI - Adults ${id}`, 'Condition 1: goods']] as const) {
    await open(page, 'Shop rules')
    await page.getByRole('button', { name: new RegExp(`^${template}`) }).click()
    await page.getByLabel('Name. Customers read it on the receipt.').fill(name)
    await page.getByLabel(goods, { exact: true }).selectOption({ label: type })
    await expect(page.getByLabel('Try it')).toContainText(`“${type}”`)
    await expect(page.getByLabel('Try it')).toContainText('Only a trial')
    await page.getByRole('button', { name: 'Save as draft' }).click()
    await expect(page.getByRole('heading', { name: `New: Rule "${name}"` })).toBeVisible()
    await boss.goto(page.url())
    await approveAndPublish(boss)
  }

  // A half typed name does not mean all goods.
  await open(page, 'Shop rules')
  await page.getByRole('button', { name: /^Big basket/ }).click()
  await page.getByLabel('Goods that get cheaper', { exact: true }).selectOption({ label: 'One product…' })
  await page.getByLabel('Goods that get cheaper: product').fill('Bott')
  await page.getByRole('button', { name: 'Save as draft' }).click()
  await expect(page.getByRole('heading', { name: 'New rule' })).toBeVisible()
  await page.getByLabel('Goods that get cheaper: product').fill(`AI - Bottle ${id} (WINE-${id.toUpperCase()})`)
  await expect(page.getByLabel('Try it')).toContainText(`AI - Bottle ${id}`)

  await open(page, 'Shop settings')
  await open(page, 'Shop rules')
  await expect(page.getByText(`Everywhere: of every 3 pieces of “${type}”, the cheapest one is free.`)).toBeVisible()

  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByLabel('Find a product to tap').fill(`Bottle ${id}`)
  await page.locator('.tile').click()
  await expect(page.getByText('Total: 100,000 VND')).toBeVisible()
  await page.getByLabel(`Quantity of AI - Bottle ${id}`).fill('3')
  await expect(page.getByText('Total: 200,000 VND')).toBeVisible()
  const rules = page.getByRole('list', { name: 'Rules of the shop' })
  await expect(rules).toContainText(`AI - Three for two ${id}`)
  await expect(page.getByRole('button', { name: 'Take cash and complete sale' })).toBeDisabled()
  // The next customer is asked again.
  await rules.getByLabel('The customer is 18 or older.').check()
  await page.getByRole('button', { name: `Remove AI - Bottle ${id}` }).click()
  await page.locator('.tile').click()
  await expect(rules.getByLabel('The customer is 18 or older.')).not.toBeChecked()
  await page.getByLabel(`Quantity of AI - Bottle ${id}`).fill('3')
  await expect(page.getByText('Total: 200,000 VND')).toBeVisible()
  await rules.getByLabel('The customer is 18 or older.').check()
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText('Sold.')).toBeVisible()

  await page.getByRole('link', { name: 'Print the receipt' }).click()
  await expect(page.getByLabel('Receipt')).toContainText(`AI - Three for two ${id}`)
  await expect(page.getByLabel('Receipt')).toContainText('100,000')
})
