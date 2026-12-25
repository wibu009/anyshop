import { expect, test, type Page } from '@playwright/test'
import { owner } from '../playwright.config'
import { confirmWithPassword, open, openAsOwner, openShift, publishType, sandbox, signIn, stockOf } from './helpers'

// The milestone 8 acceptance check in docs/ROADMAP.md. The application is really opened without a connection here, from
// what the browser has saved. What happens to sales that do not fit is in the server tests, in Orders/OfflineSaleTests.

async function sell(page: Page, name: string, received?: string) {
  await page.getByLabel('Find a product to tap').fill(name)
  await page.getByRole('button', { name }).first().click()
  if (received) await page.getByLabel(/Cash received/).fill(received)
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
}

test('a till sells without a connection, also after a restart, and everything arrives later', async ({ browser }) => {
  test.slow()
  const id = Date.now().toString(36)
  const name = `AI - Ink ${id}`
  await publishType(browser, `AI - Ink ${id}`, undefined, async (form) => {
    await form.getByRole('button', { name: 'Add extras' }).click()
    await form.getByLabel('What it is about').fill('Bottle')
    await form.getByRole('textbox', { name: 'To choose' }).fill('Glass')
    await form.getByLabel('Adds to the price').fill('3000')
  })
  const context = await browser.newContext()
  const page = await context.newPage()
  await signIn(page)
  await openShift(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]
  const type = types.find((t) => t.name === name)!
  const product = (await (
    await page.request.post('/api/products', {
      data: {
        productTypeId: type.id, name, sku: `INK-${id}`, price: '12000', attributes: Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI'])),
        options: {},
      },
    })
  ).json()) as { variants: { id: string }[] }
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  const received = await page.request.post('/api/goods-receipts', {
    data: { id: crypto.randomUUID(), locationId: locations.find((l) => l.name === sandbox)!.id, lines: [{ variantId: product.variants[0]!.id, quantity: '3', unitCost: '5000' }] },
  })
  expect(received.status()).toBe(201)

  // The cashier asks for it, and the owner allows it.
  await open(page, 'Till without a connection')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByLabel('Name of the till').fill(`AI - Till ${id}`)
  await page.getByRole('button', { name: 'Ask the owner' }).click()
  await expect(page.getByText('has not allowed')).toBeVisible()
  const boss = await openAsOwner(browser)
  await open(boss, 'Offline sales')
  await boss.getByRole('button', { name: `Allow AI - Till ${id}` }).click()
  await confirmWithPassword(boss, owner.password)
  await expect(boss.getByRole('region', { name: `AI - Till ${id}` })).toContainText('Allowed')
  await page.getByRole('button', { name: 'Look again' }).click()
  await expect(page.getByText('Ready', { exact: true })).toBeVisible()
  await page.evaluate(async () => (await navigator.serviceWorker.ready).active?.state)

  // The internet is gone. The application opens all the same.
  await context.setOffline(true)
  await page.goto('/admin/')
  await expect(page.getByRole('heading', { name: 'Sell without a connection' })).toBeVisible()
  await sell(page, name, '20000')
  await expect(page.getByText(/Sold\. Order T\d+-000001/)).toContainText('Give 8,000 VND back')
  await page.reload()
  await expect(page.getByRole('listitem').filter({ hasText: '-000001' })).toContainText('12,000 VND')
  await page.getByLabel('Find a product to tap').fill(name)
  await page.getByRole('button', { name }).first().click()
  // What the server would refuse later is refused now, while the customer is still here.
  await page.getByLabel(`Quantity of ${name}`).fill('1.5')
  await expect(page.getByRole('alert')).toContainText('whole number')
  await expect(page.getByRole('button', { name: 'Take cash and complete sale' })).toBeDisabled()
  await page.getByLabel(`Quantity of ${name}`).fill(' 1 ')
  await page.getByLabel(/Cash received/).fill('20000.0')
  await expect(page.getByRole('button', { name: 'Take cash and complete sale' })).toBeDisabled()
  await page.getByLabel(/Cash received/).fill('')
  await page.getByLabel(`Discount on ${name}`).fill('10%')
  await expect(page.getByText('Total: 10,800 VND')).toBeVisible()
  await page.getByLabel(`Discount on ${name}`).fill('')
  // The till adds the extras by itself, exactly like the server.
  await page.getByRole('checkbox', { name: 'Glass +3,000' }).check()
  await expect(page.getByText('Total: 15,000 VND')).toBeVisible()

  // It comes back in the middle of a sale. Nothing is lost, and what waited is sent.
  await context.setOffline(false)
  await expect(page.getByText(/^There is a connection\./)).toBeVisible({ timeout: 20_000 })
  await expect(page.getByText('Not sent yet')).toHaveCount(0)
  // This customer pays by bank transfer, which whoever sells sees on their own phone.
  await page.getByRole('button', { name: 'Bank transfer', exact: true }).click()
  await page.getByRole('button', { name: 'The money arrived, complete sale' }).click()
  await expect(page.getByText(/Sold\. Order T\d+-000002/)).toContainText('15,000 VND by bank transfer')
  await page.getByRole('link', { name: 'Go on on the normal page' }).click()
  await expect(page.getByRole('heading', { name: 'Sell at the counter' })).toBeVisible()
  await open(page, 'Orders')
  await expect(page.getByRole('link', { name: /^T\d+-000001$/ }).first()).toBeVisible()
  await expect(await stockOf(page, name)).toHaveText('1')

  // The line is dead, but the network looks fine: nothing answers any more.
  await open(page, 'Orders')
  await context.route('**/api/**', () => undefined)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Goods' }).click()
  await expect(page.getByRole('link', { name: 'Go on selling without it' })).toBeVisible({ timeout: 15_000 })
  await context.unroute('**/api/**')
  await expect(page.getByRole('link', { name: 'Go on selling without it' })).toHaveCount(0, { timeout: 20_000 })

  // The price changed while the till was away, so somebody has to look at it.
  await open(page, 'Till without a connection')
  await context.setOffline(true)
  await expect(page.getByRole('heading', { name: 'Sell without a connection' })).toBeVisible({ timeout: 20_000 })
  await boss.request.put(`/api/variants/${product.variants[0]!.id}/price`, { data: { price: '15000' } })
  await sell(page, name)
  await expect(page.getByText(/Sold\. Order T\d+-000003/)).toBeVisible()
  await context.setOffline(false)
  await expect(page.getByText('Not sent yet')).toHaveCount(0, { timeout: 20_000 })
  await boss.reload()
  const card = boss.getByRole('region', { name: /Sale T\d+-000003/ })
  await expect(card).toBeVisible()
  await expect(boss.getByRole('region', { name: /Sale T\d+-000002/ })).toHaveCount(0)
  await expect(card).toContainText('sold for 12000, but the price is 15000')
  await card.getByRole('button', { name: 'Done' }).click()
  await expect(card).toHaveCount(0)
  await context.close()
})
