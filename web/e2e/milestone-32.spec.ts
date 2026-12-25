import { expect, test } from '@playwright/test'
import { approveAndPublish, open, openAsOwner, openShift, publishType, sandbox, signIn } from './helpers'

// The milestone 32 acceptance check in docs/ROADMAP.md, a gift card is sold, spent in two orders, and a debt until then.
// Points are earned, spent, and taken back with a return.

test('a gift card is sold, spent in two orders, and gets money back', async ({ page, browser }) => {
  test.slow()
  const id = Date.now().toString(36)
  const [type, tea] = [`AI - Gift tea ${id}`, `AI - Peach tea ${id}`]
  await publishType(browser, type, 'None')
  const turn = async (value: 'true' | 'false') => {
    const owner = await openAsOwner(browser)
    await open(owner, 'Shop settings')
    await owner.getByLabel(/^Gift cards/).selectOption(value)
    await owner.getByRole('button', { name: 'Save as draft' }).click()
    await approveAndPublish(owner)
    await owner.context().close()
  }
  await turn('true')

  await signIn(page)
  await openShift(page)
  await open(page, 'New product')
  await page.getByLabel('Product type').selectOption({ label: type })
  await page.getByLabel('Name', { exact: true }).fill(tea)
  await page.getByLabel('SKU').fill(`ai-g-${id}`)
  await page.getByLabel('Selling price').fill('35000')
  await page.getByLabel('Author').fill('Mai')
  await page.getByRole('button', { name: 'Create product' }).click()
  await expect(page.getByText(`Created “${tea}”`)).toBeVisible()

  await open(page, 'Gift cards')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByLabel('How much is on it').fill('50000')
  await page.getByRole('button', { name: 'Take cash and make the card' }).click()
  const card = page.getByRole('region', { name: 'The new gift card' })
  const code = (await card.locator('.gift-card-code').textContent())!
  expect(code).toMatch(/^([2-9A-Z]{4}-){3}[2-9A-Z]{4}$/)
  await expect(page.getByText('The shop owes 50,000 on gift cards.')).toBeVisible()
  await card.getByRole('button', { name: 'The customer has it' }).click()
  // Nobody sees it a second time.
  await expect(page.getByText(code)).toHaveCount(0)

  // Somebody gives their card and changes their mind. It does not pay for the next customer.
  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('searchbox', { name: 'Find a product to tap' }).fill(tea)
  await page.getByRole('button', { name: tea }).first().click()
  await page.getByRole('button', { name: 'Pay with a gift card' }).click()
  await page.getByLabel('Code of the gift card').fill(code)
  await page.keyboard.press('Enter')
  await expect(page.getByRole('list', { name: 'Gift cards' })).toBeVisible()
  await page.getByRole('button', { name: `Remove ${tea}` }).click()
  await page.getByRole('button', { name: tea }).first().click()
  await expect(page.getByRole('button', { name: 'Take cash and complete sale' })).toBeEnabled()
  await expect(page.getByRole('list', { name: 'Gift cards' })).toHaveCount(0)
  // Scanned into the wrong field, the code goes nowhere and stays on no screen.
  await page.getByLabel('Scan or type a barcode, SKU or serial number').fill(code)
  await page.keyboard.press('Enter')
  await expect(page.getByText('This was a gift card.')).toBeVisible()
  await expect(page.getByText(code)).toHaveCount(0)

  const sell = async (button: string) => {
    await open(page, 'Stock')
    page.once('dialog', (dialog) => void dialog.accept())
    await open(page, 'Sell')
    await page.getByLabel('Location').selectOption({ label: sandbox })
    await page.getByRole('searchbox', { name: 'Find a product to tap' }).fill(tea)
    await page.getByRole('button', { name: tea }).first().click()
    await page.getByRole('button', { name: 'Pay with a gift card' }).click()
    // A scanner types it and presses Enter, which must not complete the sale.
    await page.getByLabel('Code of the gift card').fill(code.toLowerCase())
    await page.keyboard.press('Enter')
    await expect(page.getByRole('list', { name: 'Gift cards' })).toContainText(`…${code.slice(-4)}`)
    await page.getByRole('button', { name: button }).click()
  }
  await sell('Pay with the gift card')
  await expect(page.getByText('35,000 VND with a gift card.')).toBeVisible()
  // The rest of the card, and the rest of the price in cash.
  await sell('Take cash and complete sale')
  await expect(page.getByText('20,000 VND in cash, 15,000 VND with a gift card.')).toBeVisible()

  // The tea comes back. The card gets its part first.
  await page.getByRole('status').getByRole('link', { name: /^C-/ }).click()
  await page.getByRole('checkbox', { name: `Return ${tea}` }).check()
  await expect(page.getByText(`15,000 VND of it goes back to the gift card …${code.slice(-4)}`)).toBeVisible()
  await page.getByRole('button', { name: 'Take back and refund cash' }).click()
  await expect(page.getByText('Goods are taken back')).toBeVisible()

  await open(page, 'Gift cards')
  await expect(page.getByText('The shop owes 15,000 on gift cards.')).toBeVisible()
  await page.getByRole('button', { name: new RegExp(`^…${code.slice(-4)}`) }).click()
  await expect(page.getByRole('list', { name: /^What happened to the card/ }).getByRole('listitem')).toHaveCount(4)
  // The shop stops with gift cards. The customer gets what is left, and only then the page is gone.
  await turn('false')
  // Only a person pays a card out, not an AI.
  const person = await openAsOwner(browser)
  await open(person, 'Gift cards')
  await person.getByLabel('Location').selectOption({ label: sandbox })
  await expect(person.getByLabel('How much is on it')).toHaveCount(0)
  await person.getByRole('button', { name: new RegExp(`^…${code.slice(-4)}`) }).click()
  await person.getByLabel('Reason, if you change something').fill('The shop stops with gift cards')
  await person.getByRole('button', { name: 'Pay 15,000 back in cash' }).click()
  await expect(person.getByText('The shop owes 0 on gift cards.')).toBeVisible()
  await person.context().close()
  await page.reload()
  await expect(page.getByRole('navigation', { name: 'Counter' }).getByRole('link', { name: 'Gift cards' })).toHaveCount(0)
})

test('a customer earns points, uses them, and a return takes them back', async ({ page, browser }) => {
  test.slow()
  const id = Date.now().toString(36)
  const [type, tea, name] = [`AI - Point tea ${id}`, `AI - Rose tea ${id}`, `AI - Mai ${id}`]
  await publishType(browser, type, 'None')
  const turn = async (amount: string, worth: string) => {
    const owner = await openAsOwner(browser)
    await open(owner, 'Shop settings')
    await owner.getByLabel(/^Amount for one point/).fill(amount)
    await owner.getByLabel(/^What one point is worth/).fill(worth)
    await owner.getByRole('button', { name: 'Save as draft' }).click()
    await approveAndPublish(owner)
    await owner.context().close()
  }
  await turn('1000', '100')

  await signIn(page)
  await openShift(page)
  await open(page, 'New product')
  await page.getByLabel('Product type').selectOption({ label: type })
  await page.getByLabel('Name', { exact: true }).fill(tea)
  await page.getByLabel('SKU').fill(`ai-p-${id}`)
  await page.getByLabel('Selling price').fill('35000')
  await page.getByLabel('Author').fill('Mai')
  await page.getByRole('button', { name: 'Create product' }).click()
  await expect(page.getByText(`Created “${tea}”`)).toBeVisible()

  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  const slip = page.getByRole('complementary', { name: 'Current sale' })
  const add = async () => {
    await page.getByRole('searchbox', { name: 'Find a product to tap' }).fill(tea)
    await page.getByRole('button', { name: tea }).first().click()
  }
  await add()
  await slip.getByRole('button', { name: 'Add a customer' }).click()
  await slip.getByLabel(/^Customer: a part of the name/).fill(name)
  await slip.getByRole('button', { name: 'New customer' }).click()
  // What somebody searched for is the name already, unless it looks like a phone number.
  await slip.getByLabel('Name').fill(name)
  await slip.getByLabel('Phone').fill(`09${String(Date.now()).slice(-8)}`)
  await slip.getByRole('button', { name: 'Add the customer' }).click()
  await expect(slip.getByText('Earns 35 points.')).toBeVisible()
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText('35,000 VND in cash.')).toBeVisible()

  // The next time they are worth 3,500.
  await add()
  await slip.getByRole('button', { name: 'Add a customer' }).click()
  await slip.getByLabel(/^Customer: a part of the name/).fill(name)
  await slip.getByRole('button', { name: new RegExp(name) }).click()
  await expect(slip.getByText('Has 35 points.')).toBeVisible()
  await slip.getByRole('checkbox', { name: 'Use 35 points, 3,500 VND less' }).check()
  await expect(slip.getByText('Total: 31,500 VND')).toBeVisible()
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText('31,500 VND in cash.')).toBeVisible()
  await page.getByRole('link', { name: 'Print the receipt' }).click()
  await expect(page.getByRole('article', { name: 'Receipt' })).toContainText('Used 35 points: −3,500 VND')
  await expect(page.getByRole('article', { name: 'Receipt' })).toContainText('Points: +31, now 31')

  // The goods come back, and so do the points that were used.
  await open(page, 'Orders')
  await page.getByRole('link', { name: /^C-/ }).first().click()
  await expect(page.getByText('35 points for 3,500 VND')).toBeVisible()
  await page.getByRole('checkbox', { name: `Return ${tea}` }).check()
  await page.getByRole('button', { name: 'Take back and refund cash' }).click()
  await expect(page.getByText('Goods are taken back')).toBeVisible()
  await expect(page.getByText('they have 35 now.')).toBeVisible()
  await open(page, 'Customers')
  await page.getByRole('link', { name }).click()
  const moves = page.getByRole('list', { name: 'What happened to the points' })
  await expect(moves.getByRole('listitem')).toHaveCount(5)
  await expect(moves).toContainText('-31')
  await turn('0', '0')
})
