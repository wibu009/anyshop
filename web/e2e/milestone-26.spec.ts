import { expect, test, type Page } from '@playwright/test'
import { carriers, owner } from '../playwright.config'
import { confirmWithPassword, open, openAsOwner, openWebShop, publishType, sandbox, signIn } from './helpers'

// The milestone 26 acceptance check in docs/ROADMAP.md. A simulator plays the carriers and speaks as their documentation says.
// Lost answers, forged messages and many people at once are in the server tests, in Online/CarrierTests.

/** The driver does something, and tells nobody. */
async function drive(page: Page, code: string, button: string) {
  await page.goto(carriers)
  await page.locator('form').filter({ hasText: code }).getByRole('button', { name: button, exact: true }).click()
}

/** The first sensitive change asks for the password, and the next ones do not. */
async function confirmIfAsked(boss: Page) {
  await boss.waitForLoadState('networkidle')
  if (await boss.getByRole('dialog', { name: 'Confirm that it is you' }).isVisible()) await confirmWithPassword(boss, owner.password)
}

async function disconnect(boss: Page) {
  // It also asks about parcels that are still with the carrier.
  boss.removeAllListeners('dialog')
  boss.on('dialog', (d) => void d.accept())
  await boss.getByRole('button', { name: 'Disconnect GHN' }).click()
  await confirmIfAsked(boss)
  await expect(boss.getByRole('heading', { name: 'Connect GHN' })).toBeVisible()
}

test('the carrier says the fee, comes for the parcel and says where it is', async ({ page, browser }) => {
  test.setTimeout(120_000)
  const id = Date.now().toString(36)
  const name = `AI - Lamp ${id}`
  await openWebShop(browser)
  await publishType(browser, name)
  await signIn(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]
  const type = types.find((x) => x.name === name)!
  const product = (await (
    await page.request.post('/api/products', {
      data: { productTypeId: type.id, name, sku: `LAMP-${id}`, price: '60000', attributes: Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI'])), options: {} },
    })
  ).json()) as { id: string; variants: { id: string }[] }
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  await page.request.post('/api/goods-receipts', {
    data: { id: crypto.randomUUID(), locationId: locations.find((l) => l.name === sandbox)!.id, lines: [{ variantId: product.variants[0]!.id, quantity: '5', unitCost: '4000' }] },
  })
  await page.goto(`/admin/#/products/${product.id}`)
  await page.getByRole('button', { name: `Edit LAMP-${id.toUpperCase()}` }).click()
  await page.getByLabel(/^Weight of/).fill('450')
  await page.getByRole('button', { name: 'Save', exact: true }).click()
  await expect(page.getByRole('cell', { name: '450', exact: true })).toBeVisible()
  await page.getByLabel('Show it in the web shop').check()
  await page.getByRole('button', { name: 'Save product' }).click()
  const address = (await page.getByRole('link', { name: 'Look at it' }).getAttribute('href'))!

  // Only a person who owns the shop connects a carrier.
  const boss = await openAsOwner(browser)
  await open(boss, 'Carriers')
  // A run that stopped halfway may have left it connected.
  await expect(boss.getByRole('heading', { name: /GHN$/ })).toBeVisible()
  if (await boss.getByRole('button', { name: 'Disconnect GHN' }).isVisible()) await disconnect(boss)
  await boss.getByLabel('Which system').first().selectOption('Practice')
  const ghn = boss.locator('section.card').filter({ has: boss.getByRole('heading', { name: 'Connect GHN' }) })
  await ghn.getByLabel('Token of your account').fill('not-the-token')
  await ghn.getByRole('button', { name: 'Check the token' }).click()
  await expect(ghn.getByRole('alert')).toContainText('Token is not valid!')
  await ghn.getByLabel('Token of your account').fill('practice-token')
  await ghn.getByRole('button', { name: 'Check the token' }).click()
  await expect(ghn.getByLabel('Where the driver fetches the goods')).toContainText('GHN Shirt Shop')
  await ghn.getByRole('button', { name: 'Connect GHN' }).click()
  await confirmIfAsked(boss)
  await expect(boss.getByText('The driver comes to: GHN Shirt Shop')).toBeVisible()

  // The customer sees what the carrier says before ordering.
  const customer = await (await browser.newContext()).newPage()
  await customer.goto(address)
  await customer.getByRole('button', { name: 'Add to cart' }).click()
  await customer.goto('/checkout')
  await expect(customer.getByText('After you choose the ward')).toBeVisible()
  await expect(customer.getByRole('button', { name: /^Order/ })).toBeDisabled()
  await customer.getByLabel('Name', { exact: true }).fill('Lan')
  await customer.getByLabel('Phone number').fill(`09${String(Date.now()).slice(-8)}`)
  await customer.getByLabel('Province or city').selectOption('Hồ Chí Minh')
  await customer.getByLabel('Ward or commune').selectOption('Phường Hòa Hưng')
  await customer.getByLabel('Number and street').fill('72 Test Street')
  await expect(customer.getByText('with GHN')).toBeVisible()
  await expect(customer.locator('.totals')).toContainText('20,900')
  await customer.getByRole('button', { name: /^Order/ }).click()
  await expect(customer.getByRole('heading', { name: 'Thank you! We have your order' })).toBeVisible()
  await expect(customer.locator('main')).toContainText(/W-\d+/)
  const number = /W-\d+/.exec((await customer.locator('main').textContent())!)![0]

  // One click, and the carrier has a parcel with its own code.
  await open(page, 'Online orders')
  await page.getByRole('link', { name: number }).click()
  await expect(page.getByLabel('Weight in grams')).toHaveValue('450')
  await page.getByRole('button', { name: 'Ask GHN to come' }).click()
  await expect(page.getByText('The carrier comes for it')).toBeVisible({ timeout: 15_000 })
  const code = /LAD\d+/.exec((await page.getByRole('heading', { name: /GHN LAD/ }).textContent())!)![0]
  const label = page.waitForEvent('popup')
  await page.getByRole('button', { name: 'Print the label' }).click()
  await expect((await label).getByRole('heading', { name: 'Practice label' })).toBeVisible()
  // Nobody can cancel the order while a driver is on the way to the shop.
  await expect(page.getByText('Cancel this order')).toHaveCount(0)
  await customer.reload()
  await expect(customer.getByRole('button', { name: /Cancel/ })).toHaveCount(0)

  // The driver takes it. The message of the carrier says so, and the shop asks whether it is true.
  const { id: link } = ((await (await page.request.get('/api/carriers')).json()) as { id: string; provider: string }[]).find((c) => c.provider === 'ghn')!
  const driver = await (await browser.newContext()).newPage()
  const tell = async (button: string) => {
    await drive(driver, code, button)
    const answer = await driver.request.post(`http://localhost:5081/api/carriers/${link}/events`, { data: { OrderCode: code, Type: 'switch_status', Status: 'whatever' } })
    expect(answer.status()).toBe(200)
  }
  await tell('Picked up')
  await expect(page.getByText('The carrier has it')).toBeVisible({ timeout: 40_000 })
  await tell('Out for delivery')
  await tell('Delivered')
  await expect(async () => {
    await customer.reload()
    await expect(customer.locator('.journey')).toContainText('Delivered', { timeout: 1_000 })
  }).toPass({ timeout: 20_000 })
  await expect(customer.locator('.journey')).toContainText('Handed to GHN')
  await open(page, 'Money from carriers')
  await expect(page.getByRole('row', { name: new RegExp(number) })).toContainText('GHN')

  // Without the carrier, the shop works as before.
  await disconnect(boss)
})
