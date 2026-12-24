import { expect, test, type Page } from '@playwright/test'
import { open, openAsOwner, publishType, sandbox, signIn } from './helpers'

// The milestone 20 acceptance check in docs/ROADMAP.md. What the ledger, the reports and the books say, who may do what, and
// what keeps a location open is in the server tests, in Inventory/TransferTests.

const stockAt = async (page: Page, name: string, place: string) => {
  await open(page, 'Stock')
  const table = page.locator('main').getByRole('table')
  await expect(table.getByRole('columnheader', { name: place, exact: true })).toBeVisible()
  await page.waitForLoadState('networkidle')
  const index = (await table.getByRole('columnheader').allTextContents()).indexOf(place)
  return table.getByRole('row').filter({ hasText: name }).getByRole('cell').nth(index)
}

test('a shop opens a second location, sends goods there and closes it again', async ({ page, browser }) => {
  test.slow()
  const id = Date.now().toString(36)
  const [second, name] = [`AI - Corner ${id}`, `AI - Pen ${id}`]
  await publishType(browser, name)
  const boss = await openAsOwner(browser)
  await open(boss, 'Locations')
  await boss.getByLabel('Name', { exact: true }).fill(second)
  await boss.getByLabel('Address on its receipts (optional)').fill('7 Corner Street')
  await boss.getByRole('button', { name: 'Add the location' }).click()
  await expect(boss.getByRole('row').filter({ hasText: second })).toContainText('7 Corner Street')

  await signIn(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]
  const type = types.find((x) => x.name === name)!
  const product = (await (
    await page.request.post('/api/products', {
      data: { productTypeId: type.id, name, sku: `PEN-${id}`, price: '9000', attributes: Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI'])), options: {} },
    })
  ).json()) as { variants: { id: string }[] }
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  await page.request.post('/api/goods-receipts', {
    data: { id: crypto.randomUUID(), locationId: locations.find((l) => l.name === sandbox)!.id, lines: [{ variantId: product.variants[0]!.id, quantity: '5', unitCost: '4000' }] },
  })

  await open(page, 'Move goods')
  await page.getByLabel('Comes from').selectOption({ label: sandbox })
  await page.getByLabel('Goes to').selectOption({ label: second })
  await page.getByLabel('Scan or type a barcode, SKU or serial number').fill(`pen-${id}`)
  await page.getByLabel('Scan or type a barcode, SKU or serial number').press('Enter')
  await page.getByLabel(`Quantity of ${name}`).fill('3')
  // A scanner presses Enter after every code. That must not send the goods.
  await page.getByLabel(`Quantity of ${name}`).press('Enter')
  await expect(page.getByRole('region', { name: `${sandbox} to ${second}` })).toHaveCount(0)
  await page.getByRole('button', { name: 'Send the goods' }).click()
  const card = page.getByRole('region', { name: `${sandbox} to ${second}` })
  await expect(card).toContainText('3 sent')
  await expect(await stockAt(page, name, 'On the way')).toHaveText('3')

  // Nobody can close a location with goods that are still on their way.
  boss.on('dialog', (dialog) => void dialog.accept())
  await boss.getByRole('button', { name: `Close ${second}` }).click()
  await expect(boss.getByRole('alert')).toContainText('still on their way')

  // One pen got lost.
  await open(page, 'Move goods')
  page.on('dialog', (dialog) => void dialog.accept())
  await card.getByLabel(`How many of ${name} arrived`).fill('2')
  await card.getByRole('button', { name: `Received at ${second}` }).click()
  await expect(card).toHaveCount(0)
  await expect(page.getByRole('row').filter({ hasText: second })).toContainText(`Lost: 1 × ${name}`)
  await expect(await stockAt(page, name, second)).toHaveText('2')

  // The rest goes back, and then the location can close.
  await open(page, 'Move goods')
  await page.getByLabel('Comes from').selectOption({ label: second })
  await page.getByLabel('Goes to').selectOption({ label: sandbox })
  await page.getByLabel('Add a product').selectOption({ label: `${name} (PEN-${id.toUpperCase()})` })
  await page.getByLabel(`Quantity of ${name}`).fill('2')
  await page.getByRole('button', { name: 'Send the goods' }).click()
  await page.getByRole('region', { name: `${second} to ${sandbox}` }).getByRole('button', { name: `Received at ${sandbox}` }).click()
  await expect(await stockAt(page, name, sandbox)).toHaveText('4')
  await boss.getByRole('button', { name: `Close ${second}` }).click()
  await expect(boss.getByRole('row').filter({ hasText: second })).toContainText('Closed')
  await open(page, 'Move goods')
  await expect(page.getByLabel('Goes to').getByRole('option', { name: second })).toHaveCount(0)
})
