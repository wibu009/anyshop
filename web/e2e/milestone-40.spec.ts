import { expect, test, type Page } from '@playwright/test'
import { approveAndPublish, mailTo, open, openAsOwner, openShift, openWebShop, publishType, sandbox, signIn } from './helpers'

// The milestone 40 acceptance check in docs/ROADMAP.md. The server tests are Customers/ShopAccountTests and Online/ReviewTests.

/** Nothing moves any more. */
const shot = async (page: Page, name: string) => {
  await page.waitForTimeout(400)
  await page.screenshot({ path: `${test.info().outputDir}/${name}.png`, fullPage: true })
}

async function signInToShop(page: Page, email: string) {
  await page.goto('/account')
  await page.getByLabel('Your email address').fill(email)
  await page.getByRole('button', { name: 'Send me a code' }).click()
  await expect(page.getByLabel('The code from the message')).toBeFocused()
  const code = (await mailTo(page, email, 'is your code for')).slice(0, 6)
  await page.getByLabel('The code from the message').fill(code)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('heading', { name: 'My orders' })).toBeVisible()
}

test('a customer signs in, finds everything again and writes a review', async ({ page, browser }) => {
  test.setTimeout(240_000)
  const id = Date.now().toString(36)
  const [type, mug, customer, phone, email] = [`AI - Mugs ${id}`, `AI - Mug ${id}`, `Hoa ${id}`, `09${String(Date.now()).slice(-8)}`, `hoa-${id}@example.test`]
  await openWebShop(browser)
  await publishType(browser, type)
  const boss = await openAsOwner(browser)
  await open(boss, 'Shop settings')
  await boss.getByLabel('Customers can sign in').selectOption('Yes')
  await boss.getByLabel('Customers can write reviews').selectOption('Yes')
  await boss.getByRole('button', { name: 'Save as draft' }).click()
  await approveAndPublish(boss)
  await signIn(page)
  await openShift(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string }[]
  const locationId = ((await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]).find((l) => l.name === sandbox)!.id
  const product = (await (await page.request.post('/api/products', { data: { productTypeId: types.find((x) => x.name === type)!.id, name: mug, sku: `AI-M-${id}`, price: '100000', attributes: { author: 'Mai' }, options: {} } })).json()) as { id: string; slug: string; variants: { id: string }[] }
  expect((await page.request.post('/api/goods-receipts', { data: { id: crypto.randomUUID(), locationId, lines: [{ variantId: product.variants[0]!.id, quantity: '20', unitCost: '40000' }] } })).status()).toBe(201)

  // A visitor remembers the mug before signing in.
  const visitor = await (await browser.newContext({ viewport: { width: 390, height: 844 } })).newPage()
  await visitor.goto(`/product/${product.slug}`)
  await visitor.getByRole('button', { name: `Remember ${mug}` }).click()
  await expect(visitor.getByRole('button', { name: `Remember ${mug}` })).toHaveAttribute('aria-pressed', 'true')
  await visitor.getByRole('button', { name: 'Add to cart' }).click()
  await signInToShop(visitor, email)
  await visitor.getByRole('link', { name: 'Wish list' }).click()
  await expect(visitor.getByRole('link', { name: new RegExp(mug) })).toBeVisible()
  // The heart is not below another button.
  await visitor.getByRole('button', { name: `Remember ${mug}` }).click({ trial: true })
  await shot(visitor, 'wishes')

  // The order belongs to the account, and the address is there the next time.
  await visitor.goto('/checkout')
  await expect(visitor.getByLabel('Email (optional)')).toHaveValue(email)
  await visitor.getByLabel('Name', { exact: true }).fill(customer)
  await visitor.getByLabel('Phone number').fill(phone)
  await visitor.getByLabel('Address', { exact: true }).fill('1 Test Street')
  await visitor.getByLabel('Remember this address in my account').check()
  await shot(visitor, 'checkout')
  await visitor.getByRole('button', { name: 'Order now' }).click()
  await expect(visitor.getByRole('heading', { name: /Thank you/ })).toBeVisible()
  const number = (await visitor.locator('.eyebrow').first().innerText()).match(/W-\S+/i)![0]

  // On another device, the code is enough to see it again.
  const other = await (await browser.newContext()).newPage()
  await signInToShop(other, email)
  await expect(other.getByText('1 Test Street')).toBeVisible()
  await other.getByRole('button', { name: `Open order ${number}` }).click()
  await expect(other.getByRole('heading', { name: /Thank you/ })).toBeVisible()
  await expect(other.getByRole('heading', { name: 'How do you like it?' })).toBeHidden()

  // At the counter, the customer shows a code, and both are one person.
  await page.reload()
  await open(page, 'Customers')
  const form = page.getByRole('group', { name: 'New customer' })
  await form.getByLabel('Name').fill(customer)
  await form.getByLabel('Phone number').fill(phone)
  await form.getByRole('button', { name: 'Add the customer' }).click()
  await page.getByRole('link', { name: customer }).click()
  await other.goto('/account')
  await other.getByRole('button', { name: 'Show a code' }).click()
  const card = await other.locator('.connect-code').innerText()
  await shot(other, 'account')
  await page.getByLabel('The code that the customer shows you').fill(card)
  await page.getByRole('button', { name: 'Connect' }).click()
  await expect(page.getByText(`Connected with ${email}`)).toBeVisible()
  await other.reload()
  await expect(other.getByRole('heading', { name: 'In the shop' })).toBeVisible()

  // The goods arrive, and only now the customer can say something about them.
  const orders = (await (await page.request.get(`/api/customers/${page.url().split('/').at(-1)}`)).json()) as { orders: { id: string; total: string }[] }
  const shipment = crypto.randomUUID()
  expect((await page.request.post('/api/shipments', { data: { id: shipment, orderId: orders.orders[0]!.id, carrier: 'Fast Post', trackingCode: 'FP1' } })).status()).toBe(200)
  expect((await page.request.post(`/api/shipments/${shipment}/report`, { data: { report: 'Delivered', collected: orders.orders[0]!.total } })).status()).toBeLessThan(300)
  await visitor.reload()
  await expect(visitor.getByRole('heading', { name: 'How do you like it?' })).toBeVisible()
  await visitor.locator('summary').filter({ hasText: mug }).click()
  await visitor.getByRole('radio', { name: '4 of 5' }).check({ force: true })
  await visitor.getByLabel('Your words (optional)').fill('Keeps the tea warm.')
  await expect(visitor.getByLabel('Your name, as others see it')).toHaveValue(id)
  await visitor.getByLabel('Your name, as others see it').fill('Hoa')
  await shot(visitor, 'write')
  await visitor.getByRole('button', { name: 'Send the review' }).click()
  await expect(visitor.getByText('Thank you, the shop reads it first')).toBeVisible()

  const stranger = await (await browser.newContext()).newPage()
  await stranger.goto(`/product/${product.slug}`)
  await expect(stranger.getByRole('heading', { name: mug })).toBeVisible()
  await expect(stranger.getByText('Keeps the tea warm.')).toBeHidden()
  await open(page, 'Reviews')
  const review = page.getByRole('article', { name: new RegExp(mug) })
  await expect(review).toContainText('Keeps the tea warm.')
  await page.getByRole('main').screenshot({ path: `${test.info().outputDir}/read.png` })
  await review.getByRole('button', { name: 'Show it to everybody' }).click()
  await expect(review).toBeHidden()
  await stranger.reload()
  await expect(stranger.getByRole('region', { name: 'Reviews' })).toContainText('Keeps the tea warm.')
  await expect(stranger.getByText('4 of 5 stars').first()).toBeAttached()
  await shot(stranger, 'product')

  // Signing out leaves nothing on this computer.
  await other.getByRole('button', { name: 'Sign out', exact: true }).click()
  await expect(other.getByRole('heading', { name: 'Sign in' })).toBeVisible()
  await other.goto('/track')
  await expect(other.getByText(number)).toBeHidden()
  await other.goto('/wishes')
  await expect(other.getByText('Nothing is here yet')).toBeVisible()

  // The other checks count on a shop without them.
  await boss.reload()
  await open(boss, 'Shop settings')
  await boss.getByLabel('Customers can sign in').selectOption('No')
  await boss.getByLabel('Customers can write reviews').selectOption('No')
  await boss.getByRole('button', { name: 'Save as draft' }).click()
  await approveAndPublish(boss)
})
