import { expect, test } from '@playwright/test'
import { approveAndPublish, open, openAsOwner, openShift, publishType, sandbox, signIn } from './helpers'

// The milestone 32 acceptance check in docs/ROADMAP.md, the part about gift cards: one is sold, spent in two orders, and a debt until then.

test('a gift card is sold, spent in two orders, and gets money back', async ({ page, browser }) => {
  test.slow()
  const id = Date.now().toString(36)
  const [type, tea] = [`AI - Gift tea ${id}`, `AI - Peach tea ${id}`]
  await publishType(browser, type, 'None')
  const owner = await openAsOwner(browser)
  await open(owner, 'Shop settings')
  await owner.getByLabel(/^Gift cards/).selectOption('true')
  await owner.getByRole('button', { name: 'Save as draft' }).click()
  await approveAndPublish(owner)
  await owner.context().close()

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

  const sell = async (button: string) => {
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
})
