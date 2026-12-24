import { expect, test, type Page } from '@playwright/test'
import { open, openShift, publishType, sandbox, signIn } from './helpers'

// The milestone 22 acceptance check in docs/ROADMAP.md. Closed periods, permissions and the sums of a whole month are in the
// server tests, in Accounting/MoneyTests.

const digits = (text: string | null) => Number((text ?? '').replace(/[^\d-]/g, ''))
const balance = async (page: Page, account: string) => {
  await open(page, 'Money')
  const card = page.locator('.balances .card').filter({ hasText: account })
  await expect(card.locator('dd')).toBeVisible()
  return digits(await card.locator('dd').textContent())
}

test('goods are paid later, and every account keeps the right amount', async ({ page, browser }) => {
  test.slow()
  const id = Date.now().toString(36).toUpperCase()
  const [name, supplier] = [`AI - Rice ${id}`, `AI - Farm ${id}`]
  await publishType(browser, name)
  await signIn(page)
  await openShift(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]
  const type = types.find((x) => x.name === name)!
  await page.request.post('/api/products', {
    data: { productTypeId: type.id, name, sku: `RICE-${id}`, price: '30000', attributes: Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI'])), options: {} },
  })
  await open(page, 'Suppliers')
  await page.getByLabel('Name', { exact: true }).fill(supplier)
  await page.getByRole('button', { name: 'Add supplier' }).click()
  await expect(page.getByRole('row', { name: supplier })).toBeVisible()

  const drawer = page.getByRole('combobox', { name: 'Cash register' })
  const chooseDrawer = async () => drawer.selectOption((await drawer.getByRole('option').filter({ hasText: sandbox }).first().getAttribute('value'))!)
  const [cash, bank] = [await balance(page, 'Cash in the drawers'), await balance(page, 'Bank')]

  // The goods arrive, and the shop owes them.
  await open(page, 'Receive goods')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('combobox', { name: 'Supplier' }).selectOption({ label: supplier })
  await page.getByLabel('How it is paid').selectOption('Later')
  await page.getByRole('combobox', { name: 'Product' }).selectOption({ label: `${name} (RICE-${id})` })
  await page.getByLabel('Quantity').fill('10')
  await page.getByLabel('Cost per piece').fill('20000')
  await page.getByRole('button', { name: 'Receive', exact: true }).click()
  await expect(page.getByText('Goods received.')).toBeVisible()

  // Two bags go back.
  await open(page, 'Suppliers')
  await expect(page.getByRole('row', { name: supplier })).toContainText('200,000')
  await page.getByRole('link', { name: 'Send goods back' }).click()
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('combobox', { name: 'Supplier' }).selectOption({ label: supplier })
  await page.getByRole('combobox', { name: 'Product' }).selectOption({ label: `${name} (RICE-${id})` })
  await page.getByLabel('Quantity').fill('2')
  await page.getByRole('button', { name: 'Send it back' }).click()
  await expect(page.getByText('The goods are out of stock.')).toBeVisible()

  // A part is paid from the drawer, which then holds less.
  await open(page, 'Suppliers')
  await page.getByRole('link', { name: supplier }).click()
  await expect(page.getByText('We owe 160,000 VND')).toBeVisible()
  await page.getByLabel('Amount').fill('100000')
  await page.getByLabel('Paid from').selectOption('Drawer')
  await chooseDrawer()
  await page.getByRole('button', { name: 'Write it down' }).click()
  await expect(page.getByText('We owe 60,000 VND')).toBeVisible()
  expect(await balance(page, 'Cash in the drawers')).toBe(cash - 100_000)

  // Cash goes to the bank, and a mistake is taken back.
  await chooseDrawer()
  await page.getByLabel('Amount', { exact: true }).fill('50000')
  await page.getByRole('button', { name: 'Write it down' }).click()
  await expect(page.locator('.balances .card').filter({ hasText: 'Bank' }).locator('dd')).toHaveText(`${(bank + 50_000).toLocaleString('en-US')} VND`)
  await page.getByRole('button', { name: 'Reverse Cash went to the bank' }).first().click()
  const reverse = page.locator('form.reverse')
  await reverse.getByLabel('What was wrong?').fill('Counted wrong')
  await reverse.getByLabel('Cash register').selectOption((await reverse.getByRole('option').filter({ hasText: sandbox }).first().getAttribute('value'))!)
  await reverse.getByRole('button', { name: 'Reverse it' }).click()
  await expect(page.locator('.balances .card').filter({ hasText: 'Bank' }).locator('dd')).toHaveText(`${bank.toLocaleString('en-US')} VND`)

  // The gateway kept a fee.
  await page.getByLabel('What happened').selectOption('GatewayPayout')
  await page.getByLabel('What customers paid, with the fee').fill('100000')
  await page.getByLabel('Fee that the gateway kept').fill('1100')
  await page.getByRole('button', { name: 'Write it down' }).click()
  await expect(page.locator('.balances .card').filter({ hasText: 'Bank' }).locator('dd')).toHaveText(`${(bank + 98_900).toLocaleString('en-US')} VND`)

  await page.setViewportSize({ width: 390, height: 844 })
  for (const at of ['money', 'suppliers', 'send-back', 'expenses', 'receive']) {
    await page.goto(`/admin/#/${at}`)
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), at).toBe(true)
  }
  if (process.env.SHOTS) {
    await page.goto('/admin/#/money')
    await expect(page.locator('.balances .card').first()).toBeVisible()
    await page.screenshot({ path: `${process.env.SHOTS}/money-phone.png`, fullPage: true })
    await page.setViewportSize({ width: 1280, height: 800 })
    await page.screenshot({ path: `${process.env.SHOTS}/money.png`, fullPage: true })
  }
})
