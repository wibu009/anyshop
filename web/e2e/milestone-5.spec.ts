import { expect, test, type Browser, type Page } from '@playwright/test'
import { approveAndPublish, open, openAsOwner, openShift, sandbox, signIn } from './helpers'

// The milestone 5 acceptance check in docs/ROADMAP.md: the web shop and the counter share their stock, and goods that
// could not be delivered come back into stock only when they are really there.

const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64')
let shopName = ''

/** A person opens the shop: only they may publish and choose which stock it sells. */
async function openWebShop(browser: Browser) {
  const page = await openAsOwner(browser)
  await open(page, 'Quick start')
  await page.getByRole('button', { name: 'Set up a book shop' }).click()
  await expect(page.getByRole('heading', { name: 'Decide' })).toBeVisible()
  if (await page.getByRole('button', { name: 'Approve this revision' }).isEnabled()) await approveAndPublish(page)

  await open(page, 'Shop settings')
  shopName = `Shop ${Date.now().toString(36)}`
  await page.getByLabel(/^Shop name/).fill(shopName)
  await page.getByRole('button', { name: 'Save as draft' }).click()
  await approveAndPublish(page)

  await open(page, 'Web shop')
  await page.getByRole('button', { name: sandbox }).click()
  await expect(page.getByRole('button', { name: sandbox })).toHaveAttribute('aria-pressed', 'true')
  const start = page.getByRole('button', { name: 'Open the web shop' })
  if (await start.isVisible()) {
    await start.click()
    await approveAndPublish(page)
  }
  await page.context().close()
}

/** A product with stock, a picture and a place in the web shop. Returns its address there. */
async function sellOnline(page: Page, name: string, stock: string) {
  const sku = name.replace('AI - ', '').replaceAll(' ', '-').toUpperCase()
  await open(page, 'New product')
  await page.getByLabel('Product type').selectOption({ label: 'Book' })
  for (const [label, value] of Object.entries({ Author: 'AI', SKU: sku, 'Selling price': '50000' })) await page.getByLabel(label).fill(value)
  await page.getByLabel('Name', { exact: true }).fill(name)
  await page.getByRole('button', { name: 'Create product' }).click()
  await expect(page.getByText(`Created “${name}”`)).toBeVisible()
  await open(page, 'Receive goods')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('combobox', { name: 'Product' }).selectOption({ label: `${name} (${sku})` })
  await page.getByLabel('Quantity').fill(stock)
  await page.getByLabel('Cost per piece').fill('30000')
  await page.getByRole('button', { name: 'Receive', exact: true }).click()
  await expect(page.getByText('Goods received.')).toBeVisible()

  await open(page, 'Stock')
  await page.getByRole('link', { name }).click()
  await page.getByLabel('Description').fill('A **good** book.')
  await page.getByRole('button', { name: 'Add a picture' }).click()
  await page.getByLabel('Choose picture files').setInputFiles({ name: 'ai-cover.png', mimeType: 'image/png', buffer: png })
  await expect(page.getByRole('img', { name: 'Picture 1' })).toBeVisible()
  await page.getByLabel('Show it in the web shop').check()
  await page.getByRole('button', { name: 'Save product' }).click()
  await expect(page.getByText('Saved.')).toBeVisible()
  return (await page.getByRole('link', { name: 'Look at it' }).getAttribute('href'))!
}

const fillContact = async (page: Page) => {
  await page.getByLabel('Name', { exact: true }).fill('Lan')
  await page.getByLabel('Phone number').fill(`09${String(Date.now()).slice(-8)}`)
  await page.getByLabel('Address').fill('1 Test Street')
}

async function stockOf(page: Page, name: string) {
  await open(page, 'Stock')
  const column = (await page.getByRole('columnheader').allTextContents()).indexOf(sandbox)
  return page.getByRole('row', { name }).getByRole('cell').nth(column)
}

test('the web shop and the counter share the last pieces, and a failed delivery returns only what came back', async ({ browser, page }) => {
  test.slow()
  await openWebShop(browser)
  await signIn(page)
  await openShift(page)
  const name = `AI - Shared ${Date.now().toString(36)}`
  const address = await sellOnline(page, name, '2')

  // A visitor finds the book and orders one of the two pieces, without an account.
  const visitor = await (await browser.newContext()).newPage()
  await visitor.goto('/products')
  await visitor.getByRole('searchbox').first().fill(name)
  await visitor.getByRole('searchbox').first().press('Enter')
  await visitor.getByRole('link', { name }).first().click()
  await expect(visitor).toHaveURL(new RegExp(`${address}$`))
  await expect(visitor.getByText('good', { exact: true })).toBeVisible()
  await visitor.getByRole('button', { name: 'Add to cart' }).click()
  await visitor.getByRole('link', { name: 'Go to the cart' }).click()
  await visitor.getByRole('link', { name: 'Order', exact: true }).click()
  await fillContact(visitor)
  await visitor.getByRole('button', { name: 'Order now' }).click()
  await expect(visitor.getByRole('heading', { name: /Thank you/ })).toBeVisible()
  const number = (await visitor.getByText(/^Order W-\d+$/).textContent())!.replace('Order ', '')
  await expect(await stockOf(page, name)).toContainText('1 reserved')

  // The counter can sell the other piece, but not the one that is promised.
  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByLabel('Find a product to tap').fill(name)
  await page.getByRole('button', { name }).click()
  await page.getByLabel(`Quantity of ${name}`).fill('2')
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByRole('alert')).toContainText(/1/)
  await page.getByLabel(`Quantity of ${name}`).fill('1')
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText('Sold. Order')).toBeVisible()

  // Nothing is left for the next visitor.
  const late = await (await browser.newContext()).newPage()
  await late.goto(address)
  await expect(late.getByText('Sold out').first()).toBeVisible()
  await expect(late.getByRole('button', { name: 'Add to cart' })).toHaveCount(0)

  // The delivery fails. The piece is not in the shop, so nobody can buy it yet.
  await open(page, 'Online orders')
  await page.getByRole('link', { name: number }).click()
  await page.getByLabel('Carrier').fill('AI Post')
  await page.getByRole('button', { name: 'The carrier has the goods' }).click()
  await page.getByLabel('Or: why did it fail?').fill('Nobody at home')
  await page.getByRole('button', { name: 'The delivery failed' }).click()
  await expect(page.getByText('Delivery failed, on the way back')).toBeVisible()
  const order = page.url()
  await expect(await stockOf(page, name)).toHaveText('0')
  await late.reload()
  await expect(late.getByText('Sold out').first()).toBeVisible()

  // It is back, so it can be sold again, and the customer sees what happened.
  await page.goto(order)
  await page.getByRole('button', { name: 'Close the delivery' }).click()
  await expect(page.getByText('Back in the shop', { exact: true })).toBeVisible()
  await expect(await stockOf(page, name)).toHaveText('1')
  await late.reload()
  await expect(late.getByRole('button', { name: 'Add to cart' })).toBeEnabled()
  await visitor.reload()
  await expect(visitor.getByText(/cancelled/i).first()).toBeVisible()
})

test('a customer picks an order up and pays at the counter', async ({ browser, page }) => {
  test.slow()
  await openWebShop(browser)
  await signIn(page)
  await openShift(page)
  const name = `AI - Pickup ${Date.now().toString(36)}`
  const address = await sellOnline(page, name, '1')
  const visitor = await (await browser.newContext({ viewport: { width: 390, height: 800 } })).newPage()
  await visitor.goto(address)
  await visitor.getByRole('button', { name: 'Add to cart' }).click()
  await visitor.goto('/checkout')
  await visitor.getByRole('radio', { name: /Pick up/ }).check()
  await visitor.getByLabel('Name', { exact: true }).fill('Lan')
  await visitor.getByLabel('Phone number').fill(`09${String(Date.now()).slice(-8)}`)
  await visitor.getByRole('button', { name: 'Order now' }).click()
  const number = (await visitor.getByText(/^Order W-\d+$/).textContent())!.replace('Order ', '')

  await open(page, 'Online orders')
  await page.getByRole('link', { name: number }).click()
  await page.getByLabel('Cash received').fill('100000')
  await page.getByRole('button', { name: 'Take cash and hand over' }).click()
  await expect(page.getByText('Completed')).toBeVisible()
  await expect(page.getByRole('cell', { name: 'Cash', exact: true })).toBeVisible()
  await expect(await stockOf(page, name)).toHaveText('0')
})

test('an AI agent designs the shop, a person publishes it, and only then visitors see it', async ({ browser, page }) => {
  test.slow()
  await openWebShop(browser)
  await signIn(page)
  const heading = `Hello ${Date.now().toString(36)}`
  await open(page, 'Design')
  const preview = page.frameLocator('iframe')
  await expect(preview.getByRole('banner')).toBeVisible()
  await page.getByRole('button', { name: 'Night counter' }).click()
  await expect(preview.locator('body')).toBeVisible()

  await page.getByRole('button', { name: 'Pages', exact: true }).click()
  await page.getByText('Add a block').click()
  await page.getByRole('button', { name: 'Text', exact: true }).click()
  await page.getByLabel('Title', { exact: true }).fill(heading)
  await expect(preview.getByRole('heading', { name: heading })).toBeVisible()
  // One step back and forward again.
  await page.getByRole('button', { name: 'Undo' }).click()
  await expect(preview.getByRole('heading', { name: heading })).toHaveCount(0)
  await page.getByRole('button', { name: 'Redo' }).click()
  await expect(preview.getByRole('heading', { name: heading })).toBeVisible()

  // Undo closes the block, because the blocks may be in another order.
  await page.getByText('Add a block').click()
  await page.getByRole('button', { name: 'Opening', exact: true }).click()
  await page.getByLabel('Second button', { exact: true }).fill(`Second ${heading}`)

  // Another page of the menu does not cost the work.
  await expect(preview.getByRole('link', { name: `Second ${heading}` })).toBeVisible()
  await open(page, 'Pictures')
  await open(page, 'Design')
  await expect(page.getByText('This is your work from before')).toBeVisible()
  await expect(preview.getByRole('heading', { name: heading })).toBeVisible()

  // Links work in the preview, and a click then edits the page that is on the screen.
  await preview.getByRole('banner').getByRole('link', { name: 'Help' }).click()
  await preview.locator('.block').first().click()
  await expect(page.getByLabel('Page', { exact: true })).toHaveCount(0)
  await page.getByRole('button', { name: 'All blocks' }).click()
  await expect(page.getByLabel('Page', { exact: true })).toHaveValue('help')

  const visitor = await (await browser.newContext()).newPage()
  await visitor.goto('/')
  await expect(visitor.getByRole('banner')).toContainText(shopName)
  await expect(visitor.getByRole('heading', { name: heading })).toHaveCount(0)

  await page.getByRole('button', { name: 'Save as draft' }).click()
  await expect(page.getByRole('heading', { name: 'New design of the web shop' })).toBeVisible()
  const draft = page.url()
  const owner = await openAsOwner(browser)
  await owner.goto(draft)
  await approveAndPublish(owner)
  await visitor.reload()
  await expect(visitor.getByRole('heading', { name: heading })).toBeVisible()
  await visitor.getByRole('link', { name: `Second ${heading}` }).click()
  await expect(visitor).toHaveURL(/\/products$/)
})
