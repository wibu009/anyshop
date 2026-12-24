import { expect, test } from '@playwright/test'
import { open, openShift, publishType, sandbox, signIn } from './helpers'

// The milestone 23 acceptance check in docs/ROADMAP.md. The web shop in the same history, permissions, limits under pressure
// and removing the details are in the server tests, in Customers/CustomerTests.

test('a known customer takes goods, pays later, and brings some back', async ({ page, browser }) => {
  test.slow()
  const id = Date.now().toString(36).toUpperCase()
  const [name, person, phone] = [`AI - Coffee ${id}`, `AI Lan ${id}`, `09${String(Date.now()).slice(-8)}`]
  await publishType(browser, name)
  await signIn(page)
  await openShift(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]
  const type = types.find((x) => x.name === name)!
  const product = (await (
    await page.request.post('/api/products', {
      data: { productTypeId: type.id, name, sku: `COFFEE-${id}`, price: '30000', attributes: Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI'])), options: {} },
    })
  ).json()) as { variants: { id: string }[] }
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  await page.request.post('/api/goods-receipts', {
    data: { id: crypto.randomUUID(), locationId: locations.find((l) => l.name === sandbox)!.id, lines: [{ variantId: product.variants[0]!.id, quantity: '9', unitCost: '20000' }] },
  })

  await open(page, 'Customers')
  await page.getByLabel('Name', { exact: true }).fill(person)
  await page.getByLabel('Phone number', { exact: true }).fill(phone)
  await page.getByLabel('May owe at most (optional)').fill('100000')
  await page.getByRole('button', { name: 'Add the customer' }).click()
  await expect(page.getByRole('row', { name: person })).toBeVisible()

  // Two at the counter: 20,000 now, 40,000 later. The sale waits for a moment and keeps its customer.
  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  const code = page.getByLabel('Scan or type')
  for (let i = 0; i < 2; i++) {
    await code.fill(`COFFEE-${id}`)
    await code.press('Enter')
    await expect(page.getByText(`Total: ${30 * (i + 1)},000 VND`)).toBeVisible()
  }
  await page.getByRole('button', { name: 'Add a customer' }).click()
  await page.getByLabel('Customer: a part of the name or phone number').fill(phone.slice(-6))
  await page.getByRole('button', { name: person }).click()
  await page.getByLabel(/^Pays later/).fill('40000')
  await page.getByRole('button', { name: 'Hold this sale' }).click()
  await expect(page.getByRole('button', { name: 'Hold this sale' })).toHaveCount(0)
  // This browser keeps no names, because nobody could remove them from here.
  expect(await page.evaluate(() => JSON.stringify(localStorage))).not.toContain(person)
  await page.getByRole('button', { name: `Go on with ${person}` }).click()
  await expect(page.getByLabel(/^Pays later/)).toHaveValue('40000')
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText('20,000 VND in cash, 40,000 VND later')).toBeVisible()

  // Another two would be too much.
  for (let i = 0; i < 3; i++) {
    await code.fill(`COFFEE-${id}`)
    await code.press('Enter')
    await expect(page.getByText(`Total: ${30 * (i + 1)},000 VND`)).toBeVisible()
  }
  await page.getByRole('button', { name: 'Add a customer' }).click()
  await page.getByLabel('Customer: a part of the name or phone number').fill(person)
  await page.getByRole('button', { name: person }).click()
  await expect(page.getByText('Still has to pay 40,000 VND.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'All of it later' })).toHaveCount(0)
  await page.getByLabel(/^Pays later/).fill('90000')
  await page.getByRole('button', { name: 'Complete sale, paid later' }).click()
  await expect(page.getByText('This customer may only owe 60000 more.')).toBeVisible()
  if (process.env.SHOTS) await page.screenshot({ path: `${process.env.SHOTS}/buyer.png` })
  await page.getByRole('link', { name: 'Take money for it' }).click()
  // The page before also asks for a location.
  await expect(page.getByRole('heading', { name: `Money from ${person}` })).toBeVisible()

  // The customer pays a part, and brings one piece back for the rest.
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByLabel('Pays now').fill('10000')
  await page.getByRole('button', { name: 'Take the cash' }).click()
  await expect(page.getByText('Has to pay 30,000 VND')).toBeVisible()
  await open(page, 'Customers')
  await page.getByLabel('Only who has to pay').check()
  await expect(page.getByRole('row', { name: person })).toContainText('30,000 VND')
  await page.getByRole('link', { name: person }).click()
  await page.getByRole('table').getByRole('link').first().click()
  await expect(page.getByText('30,000 VND Take the money')).toBeVisible()
  await page.getByLabel(`Return ${name}`).check()
  await page.getByLabel('How many, up to 2').fill('1')
  await expect(page.getByText('The customer has to pay 30,000 VND less for this order.')).toBeVisible()
  await page.getByRole('button', { name: 'Take the goods back' }).click()
  await expect(page.getByText('Goods are taken back. The customer has to pay less now.')).toBeVisible()
  await expect(page.getByText('Completed')).toBeVisible()

  // An empty cart is the next customer, so nobody buys on the name of the last one.
  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  const scanOne = async () => {
    await code.fill(`COFFEE-${id}`)
    await code.press('Enter')
    await expect(page.getByText('Total: 30,000 VND')).toBeVisible()
  }
  await scanOne()
  await page.getByRole('button', { name: 'Add a customer' }).click()
  await page.getByLabel('Customer: a part of the name or phone number').fill(phone.slice(0, 7))
  await page.getByRole('button', { name: person }).click()
  await page.getByLabel(/^Pays later/).fill('30000')
  await page.getByRole('button', { name: `Remove ${name}` }).click()
  await scanOne()
  await expect(page.getByRole('button', { name: 'Add a customer' })).toBeVisible()
  await expect(page.getByLabel(/^Pays later/)).toHaveCount(0)

  await page.setViewportSize({ width: 390, height: 844 })
  for (const at of ['customers', 'sell']) {
    await page.goto(`/admin/#/${at}`)
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), at).toBe(true)
  }
})
