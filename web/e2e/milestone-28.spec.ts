import { expect, test } from '@playwright/test'
import { mailTo, open, openWebShop, publishType, sandbox, signIn } from './helpers'

// A part of the milestone 28 acceptance check in docs/ROADMAP.md: what people see. The other messages
// and a mail server that does not work are in the server tests, in Online/CustomerMessageTests.

test('the owner chooses the messages, and an order says what became of them', async ({ page, browser }) => {
  test.setTimeout(120_000)
  const id = Date.now().toString(36)
  const [name, mail] = [`AI - Bowl ${id}`, `lan-${id}@example.test`]
  await openWebShop(browser)
  await publishType(browser, name)
  await signIn(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]
  const type = types.find((x) => x.name === name)!
  const product = (await (
    await page.request.post('/api/products', {
      data: { productTypeId: type.id, name, sku: `BOWL-${id}`, price: '60000', attributes: Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI'])), options: {} },
    })
  ).json()) as { variants: { id: string }[] }
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  await page.request.post('/api/goods-receipts', {
    data: { id: crypto.randomUUID(), locationId: locations.find((l) => l.name === sandbox)!.id, lines: [{ variantId: product.variants[0]!.id, quantity: '3', unitCost: '4000' }] },
  })

  await open(page, 'Shop settings')
  await expect(page.getByRole('heading', { name: 'Messages to customers' })).toBeVisible()
  await expect(page.getByLabel(/^Language of the messages/)).toHaveValue('English')

  await open(page, 'Write down an order')
  await page.getByLabel('Find a product to tap').fill(name)
  await page.getByRole('region', { name: 'Products to tap' }).getByRole('button', { name }).click()
  await page.getByLabel('Where the order came from').selectOption('Phone')
  await page.getByLabel('Name', { exact: true }).fill('Lan')
  await page.getByLabel('Phone number').fill(`09${String(Date.now()).slice(-8)}`)
  await page.getByLabel('Email (optional)').fill(mail)
  await page.getByLabel('How the customer gets it').selectOption('Pick up')
  await page.getByRole('button', { name: /^Save the order for/ }).click()
  await page.getByRole('status').getByRole('link', { name: /^W-/ }).click()
  await expect(async () => {
    await page.reload()
    await page.getByText('Emails to the customer').click()
    await expect(page.getByText('Order received: sent')).toBeVisible({ timeout: 1000 })
  }).toPass({ timeout: 20_000 })
  expect(await mailTo(page, mail, name)).toContain('/order#')
})
