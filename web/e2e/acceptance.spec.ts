import { readFileSync } from 'node:fs'
import { expect, test, type Page } from '@playwright/test'

// The browser steps of the milestone 1 acceptance check in docs/ROADMAP.md, done with the AI account.
// Its public credentials have one source: the constants in the server code.
const accounts = readFileSync(new URL('../../src/Modules/Identity/AnyShop.Modules.Identity.Application/Accounts/AiAgentAccounts.cs', import.meta.url), 'utf8')
const constant = (name: string) => {
  const value = accounts.match(new RegExp(`const string ${name} = "([^"]+)"`))?.[1]
  if (!value) throw new Error(`AiAgentAccounts.${name} was not found.`)
  return value
}
const email = constant('OwnerEmail')
const sandbox = constant('LocationName')

async function signIn(page: Page) {
  await page.goto('/')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill(constant('OwnerPassword'))
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByText(email)).toBeVisible()
}

/** Waits for the new page, so the next step cannot act on a field of the old one. */
async function open(page: Page, name: string) {
  const link = page.getByRole('link', { name, exact: true })
  await link.click()
  await expect(link).toHaveAttribute('aria-current', 'page')
}

async function createBook(page: Page) {
  const id = Date.now().toString(36)
  const [type, book] = [`AI - Book ${id}`, `AI - Dune ${id}`]
  await open(page, 'Product types')
  await page.getByLabel('Type name').fill(type)
  await page.getByRole('button', { name: 'Add attribute' }).click()
  await page.getByLabel('Attribute name').fill('Author')
  await page.getByLabel('Required').check()
  await page.getByRole('button', { name: 'Create product type' }).click()
  await expect(page.getByText(`Created “${type}”`)).toBeVisible()

  await open(page, 'New product')
  await page.getByLabel('Product type').selectOption({ label: type })
  await page.getByLabel('Name', { exact: true }).fill(book)
  await page.getByLabel('Author').fill('Frank Herbert')
  await page.getByLabel('SKU').fill(`ai-${id}`)
  await page.getByLabel('Selling price').fill('80000')
  await page.getByRole('button', { name: 'Create product' }).click()
  await expect(page.getByText(`Created “${book}”`)).toBeVisible()
  return { book, option: `${book} (AI-${id.toUpperCase()})` }
}

async function receive(page: Page, option: string, quantity: string, cost: string) {
  await open(page, 'Receive goods')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('combobox', { name: 'Product' }).selectOption({ label: option })
  await page.getByLabel('Quantity').fill(quantity)
  await page.getByLabel('Cost per piece').fill(cost)
  await page.getByRole('button', { name: 'Receive', exact: true }).click()
  await expect(page.getByText('Goods received.')).toBeVisible()
}

async function fillCart(page: Page, option: string, stock: string) {
  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByLabel('Add a product').selectOption({ label: `${option}, ${stock} in stock` })
}

/** The stock table shows price, average cost and one column per location. */
async function expectStock(page: Page, book: string, expected: { price: string; cost: string; onHand: string }) {
  await open(page, 'Stock')
  const row = page.getByRole('row', { name: book })
  await expect(page.getByRole('columnheader', { name: sandbox })).toBeVisible()
  const column = (await page.getByRole('columnheader').allInnerTexts()).indexOf(sandbox)
  await expect(row.getByRole('cell').nth(2)).toContainText(expected.price)
  await expect(row.getByRole('cell').nth(3)).toHaveText(expected.cost)
  await expect(row.getByRole('cell').nth(column)).toHaveText(expected.onHand)
}

test('sell one book and take it back', async ({ page }) => {
  await signIn(page)

  // 1 and 2: create a book, receive 10, sell 1, stock shows 9.
  const { book, option } = await createBook(page)
  await receive(page, option, '10', '50000')
  await fillCart(page, option, '10')
  await expect(page.getByText('Total: 80,000 VND')).toBeVisible()
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText('80,000 VND in cash.')).toBeVisible()
  const number = await page.getByRole('status').getByRole('link').innerText()
  await expectStock(page, book, { price: '80,000', cost: '50,000', onHand: '9' })

  // 3: a new price and a new cost do not change the old order.
  await page.getByRole('button', { name: `Change price of ${book}` }).click()
  await page.getByLabel(`New price of ${book}`).fill('90000')
  await page.getByRole('button', { name: 'Save price' }).click()
  await receive(page, option, '10', '60000')
  await expectStock(page, book, { price: '90,000', cost: '55,263.16', onHand: '19' })
  await open(page, 'Orders')
  await page.getByRole('link', { name: number, exact: true }).click()
  const line = page.getByRole('row', { name: book })
  await expect(line.getByRole('cell').nth(4)).toHaveText('80,000')
  await expect(line.getByRole('cell').nth(6)).toHaveText('50,000')
  await expect(line.getByRole('cell').nth(7)).toHaveText('30,000')

  // 4: return the book. The order stays completed, the cash is refunded, and it cannot come back twice.
  await page.getByLabel(`Return ${book}`).check()
  await page.getByRole('button', { name: 'Take back and refund cash' }).click()
  await expect(page.getByText('Goods are back in stock and the cash is refunded.')).toBeVisible()
  await expect(page.getByText('Completed', { exact: true })).toBeVisible()
  await expect(page.getByText('Refunded', { exact: true })).toBeVisible()
  await expect(line.getByRole('cell').first()).toHaveText('Returned')
  await expect(page.getByRole('button', { name: 'Take back and refund cash' })).toHaveCount(0)

  const orderId = page.url().split('/').pop()!
  const order = await (await page.request.get(`/api/orders/${orderId}`)).json()
  const again = await page.request.post('/api/returns', {
    data: { id: crypto.randomUUID(), orderId, orderLineIds: [order.lines[0].id] },
  })
  expect(again.status()).toBe(409)
  expect((await again.json()).title).toContain('already returned')

  await expectStock(page, book, { price: '90,000', cost: '55,000', onHand: '20' })

  // 4 and 5: every movement is still in the ledger, with the account that made it.
  await open(page, 'Stock ledger')
  const rows = page.getByRole('row', { name: book })
  await expect(rows).toHaveCount(4)
  for (const [index, [reason, quantity]] of [['Return', '+1'], ['Receipt', '+10'], ['Sale', '-1'], ['Receipt', '+10']].entries()) {
    await expect(rows.nth(index).getByRole('cell').nth(3)).toHaveText(reason!)
    await expect(rows.nth(index).getByRole('cell').nth(4)).toHaveText(quantity!)
    await expect(rows.nth(index)).toContainText(`${email} (AI agent)`)
  }
})

test('a sale whose answer is lost can be sent again without selling twice', async ({ page }) => {
  await signIn(page)
  const { book, option } = await createBook(page)
  await receive(page, option, '5', '50000')
  await fillCart(page, option, '5')
  await expect(page.getByText('Total: 80,000 VND')).toBeVisible()

  // The server saves the sale, but the browser never hears about it.
  await page.route('**/api/counter-sales', async (route) => {
    await route.fetch()
    await route.abort()
  })
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText('it may or may not be saved')).toBeVisible()
  await page.unroute('**/api/counter-sales')

  await page.reload()
  await page.getByRole('button', { name: 'Send again' }).click()
  await expect(page.getByText('80,000 VND in cash.')).toBeVisible()
  await expectStock(page, book, { price: '80,000', cost: '50,000', onHand: '4' })
})

test('a sale in another tab does not hide a sale whose answer was lost', async ({ page, context }) => {
  await signIn(page)
  const { book, option } = await createBook(page)
  await receive(page, option, '5', '50000')
  const other = await context.newPage()
  await other.goto('/')
  await fillCart(other, option, '5')
  await fillCart(page, option, '5')

  await page.route('**/api/counter-sales', async (route) => {
    await route.fetch()
    await route.abort()
  })
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText('it may or may not be saved')).toBeVisible()
  await page.unroute('**/api/counter-sales')

  await other.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(other.getByText('80,000 VND in cash.')).toBeVisible()

  await page.reload()
  await page.getByRole('button', { name: 'Send again' }).click()
  await expect(page.getByText('80,000 VND in cash.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Send again' })).toHaveCount(0)
  await expectStock(page, book, { price: '80,000', cost: '50,000', onHand: '3' })
})

test('leaving the page during a sale does not lose or repeat it', async ({ page }) => {
  await signIn(page)
  const { book, option } = await createBook(page)
  await receive(page, option, '5', '50000')
  await fillCart(page, option, '5')
  let release = () => {}
  const held = new Promise<void>((resolve) => (release = resolve))
  await page.route('**/api/counter-sales', async (route) => {
    await held
    await route.continue()
  })
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await open(page, 'Stock')
  await open(page, 'Sell')
  await expect(page.getByLabel('Location')).toBeDisabled()
  await expect(page.getByText('it may or may not be saved')).toHaveCount(0)

  release()
  await expect(page.getByLabel('Location')).toBeEnabled()
  await expect(page.getByText('it may or may not be saved')).toHaveCount(0)
  await expectStock(page, book, { price: '80,000', cost: '50,000', onHand: '4' })
})

test('mistakes get a clear message', async ({ page }) => {
  await page.goto('/')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill('not the password')
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('alert')).toHaveText('The email or password is wrong.')

  await signIn(page)
  const { book, option } = await createBook(page)
  await receive(page, option, '1', '50000')

  await fillCart(page, option, '1')
  await page.getByLabel(`Quantity of ${book}`).fill('2')
  await expect(page.getByText('Total: 160,000 VND')).toBeVisible()
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByRole('alert')).toContainText('1 available, 2 requested')

  await open(page, 'Stock')
  await page.getByRole('button', { name: `Change price of ${book}` }).click()
  await page.getByLabel(`New price of ${book}`).fill('90.000')
  await page.getByRole('button', { name: 'Save price' }).click()
  await expect(page.getByRole('alert')).toHaveText('Price must be a whole number of VND, without dots or commas.')
})
