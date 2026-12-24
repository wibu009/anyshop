import { expect, test, type Page } from '@playwright/test'
import { openShift, publishType, sandbox, signIn } from './helpers'
import { vietQr } from '../src/shared/lib/viet-qr'

// The milestone 19 acceptance check in docs/ROADMAP.md. What the drawer, the reports and the books say about it is in the
// server tests, in Orders/CounterPaymentTests.

const account = { bankName: 'Test Bank', bankCode: '970403', accountNumber: '0011012345678', holder: 'ANY SHOP' }

async function addProduct(page: Page, typeName: string, name: string, price: string) {
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]
  const type = types.find((t) => t.name === typeName)!
  const product = (await (
    await page.request.post('/api/products', {
      data: { productTypeId: type.id, name, sku: name.replace(/\W+/g, '-').toUpperCase(), price, attributes: Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI'])), options: {} },
    })
  ).json()) as { variants: { id: string }[] }
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  const received = await page.request.post('/api/goods-receipts', {
    data: { id: crypto.randomUUID(), locationId: locations.find((l) => l.name === sandbox)!.id, lines: [{ variantId: product.variants[0]!.id, quantity: '5', unitCost: '1000' }] },
  })
  expect(received.status()).toBe(201)
}

test('the till makes the same code for banking apps as the server', () => {
  // The same text is in Online/BotLimitTests.
  expect(vietQr('970403', '0011012345678', '180000', 'VND', 'W000123')).toBe('00020101021238570010A00000072701270006970403011300110123456780208QRIBFTTA530370454061800005802VN62110807W0001236304C572')
  expect(vietQr(null, '1', '1', 'VND', 'x')).toBeUndefined()
  expect(vietQr('970403', '1', '1', 'USD', 'x')).toBeUndefined()
})

test('a customer pays a part by bank transfer while another sale waits, and gets the money back the same way', async ({ page, browser }) => {
  test.slow()
  const id = Date.now().toString(36)
  const type = `AI - Drinks ${id}`
  await publishType(browser, type)
  await signIn(page)
  await openShift(page)
  await addProduct(page, type, `AI - Tea ${id}`, '80000')
  await addProduct(page, type, `AI - Cup ${id}`, '50000')
  // Only a person with a passkey can set the bank account of the shop.
  await page.route('**/api/counter-sales/transfer-account', (route) => route.fulfill({ json: { account } }))
  const tap = async (name: string) => {
    await page.getByLabel('Find a product to tap').fill(name)
    await page.getByRole('button', { name }).first().click()
  }
  await page.goto('/admin/#/sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })

  // The first customer forgot something. The next one is served in between, even if the page is loaded again.
  await tap(`AI - Tea ${id}`)
  await page.getByRole('button', { name: 'Bank transfer', exact: true }).click()
  const message = page.getByText(/^POS[A-Z0-9]{7}$/)
  const first = await message.textContent()
  await page.getByRole('button', { name: 'Hold this sale' }).click()
  await expect(page.getByText('Scan or tap the first product.')).toBeVisible()
  await page.reload()
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await tap(`AI - Cup ${id}`)
  // Money and messages of one customer never show up at the next one.
  await expect(page.getByRole('button', { name: 'Cash', exact: true })).toHaveAttribute('aria-pressed', 'true')
  await page.getByLabel(/Cash received/).fill('500000')
  await page.getByRole('button', { name: `Go on with AI - Tea ${id}` }).click()
  await expect(page.getByText('Total: 80,000 VND')).toBeVisible()
  await expect(page.getByRole('button', { name: `Go on with AI - Cup ${id}` })).toBeVisible()

  await expect(message).toHaveText(first!)
  await page.getByRole('button', { name: 'Some of both' }).click()
  await expect(page.getByLabel(/Cash received/)).toHaveCount(0)
  const finish = page.getByRole('button', { name: 'Everything is paid, complete sale' })
  await expect(finish).toBeDisabled()
  await page.getByLabel('By bank transfer').fill('80000')
  await expect(page.getByText('This has to be a part of the total.')).toBeVisible()
  await page.getByLabel('By bank transfer').fill('30000')
  await expect(page.getByAltText('Code for the banking app of the customer')).toBeVisible()
  await expect(page.getByText('In cash: 50,000 VND')).toBeVisible()
  await page.getByLabel(/Cash received/).fill('100000')
  await finish.click()
  await expect(page.getByText(/^Sold\. Order/)).toContainText('30,000 VND by bank transfer')
  await expect(page.getByText('Give 50,000 VND back.')).toBeVisible()
  await page.getByRole('link', { name: 'Print the receipt' }).click()
  await expect(page.getByRole('article', { name: 'Receipt' })).toContainText('Bank transfer')

  // The sale that waited is paid by transfer alone.
  await page.goto('/admin/#/sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('button', { name: `Go on with AI - Cup ${id}` }).click()
  await page.getByRole('button', { name: 'Bank transfer', exact: true }).click()
  await expect(page.getByLabel(/Cash received/)).toHaveCount(0)
  await page.getByRole('button', { name: 'The money arrived, complete sale' }).click()
  await page.getByText(/^Sold\. Order/).getByRole('link').first().click()

  // It comes back. The money goes to the bank account of the customer, not out of the drawer.
  await page.getByLabel(`Return AI - Cup ${id}`).check()
  await expect(page.getByLabel('Pay the money back later on this page, not in cash')).toBeChecked()
  await page.getByRole('button', { name: 'Take the goods back' }).click()
  await expect(page.getByRole('heading', { name: 'The shop owes the customer 50,000 VND' })).toBeVisible()
  await page.getByLabel('Bank account of the customer').fill('AI - 998877')
  await page.getByRole('button', { name: 'Ask for the refund' }).click()
  await expect(page.getByRole('heading', { name: 'Refund of 50,000 VND' })).toBeVisible()
  await page.goto('/admin/#/online-orders')
  await expect(page.getByRole('heading', { name: 'Counter sales with money to pay back' })).toBeVisible()
  await expect(page.getByRole('listitem').filter({ hasText: '50,000 VND' }).first()).toContainText('Approve the refund')

  // Somebody who works in Vietnamese can write goods off, too.
  await page.locator('.top').getByLabel('Language').first().selectOption({ label: 'Tiếng Việt' })
  await expect(page.locator('html')).toHaveAttribute('lang', 'vi')
  await page.goto('/admin/#/write-off')
  await page.getByLabel('Địa điểm').selectOption({ label: sandbox })
  await page.locator('main').getByLabel('Sản phẩm').selectOption({ label: `AI - Tea ${id} (AI-TEA-${id.toUpperCase()})` })
  await page.getByLabel('Số lượng').fill('1')
  await page.getByRole('button', { name: 'Lấy ra khỏi kho' }).click()
  await expect(page.getByRole('status').getByRole('link', { name: 'Xem sổ kho' })).toBeVisible()
})
