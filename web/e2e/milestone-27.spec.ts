import { expect, test } from '@playwright/test'
import { open, openWebShop, publishType, sandbox, signIn } from './helpers'

// The milestone 27 acceptance check in docs/ROADMAP.md. Discounts, permissions and many people at once are in the
// server tests, in Online/StaffOrderTests.

test('somebody writes down an order for a customer who sent a message', async ({ page, browser }) => {
  test.setTimeout(120_000)
  const id = Date.now().toString(36)
  const name = `AI - Vase ${id}`
  await openWebShop(browser)
  await publishType(browser, name)
  await signIn(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]
  const type = types.find((x) => x.name === name)!
  const product = (await (
    await page.request.post('/api/products', {
      data: { productTypeId: type.id, name, sku: `VASE-${id}`, price: '60000', attributes: Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI'])), options: {} },
    })
  ).json()) as { variants: { id: string }[] }
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  await page.request.post('/api/goods-receipts', {
    data: { id: crypto.randomUUID(), locationId: locations.find((l) => l.name === sandbox)!.id, lines: [{ variantId: product.variants[0]!.id, quantity: '3', unitCost: '4000' }] },
  })

  await open(page, 'Write down an order')
  await page.getByLabel('Find a product to tap').fill(name)
  await page.getByRole('region', { name: 'Products to tap' }).getByRole('button', { name }).click()
  const lines = page.getByRole('list', { name: 'Products of the order' })
  // More than the shop has is said before anybody saves it.
  await lines.getByLabel(`Quantity of ${name}`).fill('9')
  await expect(page.getByText(`You can order at most 3 of "${name}`)).toBeVisible()
  await expect(page.getByRole('button', { name: /^Save the order/ })).toBeDisabled()
  await lines.getByLabel(`Quantity of ${name}`).fill('2')

  await page.getByLabel('Where the order came from').selectOption('Zalo')
  await page.getByLabel('Name', { exact: true }).fill('Lan')
  await page.getByLabel('Phone number').fill('12')
  await page.getByLabel('How the customer gets it').selectOption('Pick up')
  await page.getByRole('button', { name: /^Save the order for/ }).click()
  // What was typed is still there after a mistake.
  await expect(page.getByText('This is not a phone number.').first()).toBeVisible()
  await page.getByLabel('Phone number').fill(`09${String(Date.now()).slice(-8)}`)
  await page.getByRole('button', { name: /^Save the order for/ }).click()

  const link = await page.getByLabel(/^Send this link to the customer/).inputValue()
  expect(link).toContain('/order#')
  await expect(lines).toBeHidden()
  const customer = await (await browser.newContext()).newPage()
  await customer.goto(link)
  await expect(customer.getByText(name).first()).toBeVisible()

  await page.getByRole('status').getByRole('link', { name: /^W-/ }).click()
  await expect(page.getByText('Zalo')).toBeVisible()
  await expect(page.getByText('To pick it up')).toBeVisible()
})
