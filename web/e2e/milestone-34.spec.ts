import { expect, test } from '@playwright/test'
import { owner } from '../playwright.config'
import { confirmWithPassword, open, openAsOwner, openShift, publishType, sandbox, signIn } from './helpers'

// The milestone 34 acceptance check in docs/ROADMAP.md, with the simulator of the provider. Lost answers are in the server
// tests, in Accounting/InvoiceTests.

test('a sale gets an invoice, a wrong buyer is replaced, and a return takes goods off', async ({ page, browser }) => {
  test.setTimeout(180_000)
  const id = Date.now().toString(36)
  const name = `AI - Vase ${id}`
  await publishType(browser, name)

  const boss = await openAsOwner(browser)
  await open(boss, 'Invoices')
  await boss.getByLabel('Which system').selectOption('Practice')
  await boss.getByLabel('User name at the provider').fill('0100109106-215')
  await boss.getByLabel('Password at the provider').fill('wrong')
  await boss.getByRole('button', { name: 'Check the password' }).click()
  await expect(boss.getByText(/mật khẩu không đúng/).first()).toBeVisible()
  await boss.getByLabel('Password at the provider').fill('practice-password')
  await boss.getByRole('button', { name: 'Check the password' }).click()
  await boss.getByLabel('Series for new invoices').selectOption({ label: 'C26MBB (invoice with value added tax)' })
  await boss.getByRole('button', { name: 'Connect the provider' }).click()
  await confirmWithPassword(boss, owner.password)
  await expect(boss.getByRole('heading', { name: 'Viettel SInvoice' })).toBeVisible()

  await signIn(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]
  const type = types.find((x) => x.name === name)!
  const product = (await (
    await page.request.post('/api/products', {
      data: { productTypeId: type.id, name, sku: `VASE-${id}`, price: '60000', attributes: Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI'])), options: {} },
    })
  ).json()) as { variants: { id: string }[] }
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  await page.request.post('/api/goods-receipts', {
    data: { id: crypto.randomUUID(), locationId: locations.find((l) => l.name === sandbox)!.id, lines: [{ variantId: product.variants[0]!.id, quantity: '5', unitCost: '4000' }] },
  })
  await openShift(page)
  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('searchbox', { name: 'Find a product to tap' }).fill(name)
  await page.getByRole('button', { name }).first().click()
  await page.getByRole('button', { name }).first().click()
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await page.getByRole('status').getByRole('link').first().click()

  const invoices = page.getByRole('region', { name: 'Electronic invoice' })
  await invoices.getByLabel('Company (optional)').fill('AI - Mai Company')
  await invoices.getByLabel('Tax code').fill('12')
  await invoices.getByRole('button', { name: 'Write the invoice' }).click()
  await expect(invoices.getByText('A tax code has 10 digits').first()).toBeVisible()
  // The provider does not know this one.
  await invoices.getByLabel('Tax code').fill('9999999999')
  await invoices.getByLabel('Address on the invoice').fill('1 Le Loi')
  await invoices.getByRole('button', { name: 'Write the invoice' }).click()
  const look = async (text: string | RegExp) =>
    expect(async () => {
      const again = invoices.getByRole('button', { name: 'Look again' })
      if (await again.isVisible()) await again.click()
      await expect(invoices.getByText(text).first()).toBeVisible({ timeout: 1000 })
    }).toPass({ timeout: 30_000 })
  await look(/không tồn tại/)
  await invoices.getByLabel('Tax code').fill('0312345678')
  await invoices.getByRole('button', { name: 'Try again with these details' }).click()
  await look('Issued')
  await expect(invoices.getByText('AI - Mai Company, 0312345678')).toBeVisible()
  await expect(invoices.getByRole('link', { name: /^C26MBB\d+$/ })).toHaveCount(1)

  // The customer has another company after all.
  await invoices.getByText('The buyer is wrong').click()
  await invoices.getByLabel('Company (optional)').fill('AI - Lan Company')
  await invoices.getByRole('button', { name: 'Replace the invoice' }).click()
  await look('Replaces another invoice')
  await expect(async () => {
    const again = invoices.getByRole('button', { name: 'Look again' })
    if (await again.isVisible()) await again.click()
    await expect(invoices.getByRole('link', { name: /^C26MBB\d+$/ })).toHaveCount(2, { timeout: 1000 })
  }).toPass({ timeout: 30_000 })

  await expect(invoices.getByText('Replaced', { exact: true })).toHaveCount(1)
  await page.getByRole('checkbox', { name: `Return ${name}` }).check()
  await page.getByLabel(/^How many, up to/).fill('1')
  await page.getByRole('button', { name: 'Take back and refund cash' }).click()
  await look('Takes returned goods off')
  await expect(async () => {
    const again = invoices.getByRole('button', { name: 'Look again' })
    if (await again.isVisible()) await again.click()
    await expect(invoices.getByRole('link', { name: /^C26MBB\d+$/ })).toHaveCount(3, { timeout: 1000 })
  }).toPass({ timeout: 30_000 })

  await boss.reload()
  await expect(boss.getByRole('row').filter({ hasText: 'Takes returned goods off' }).filter({ hasText: '−60,000' }).first()).toBeVisible()
  await boss.setViewportSize({ width: 390, height: 844 })
  expect(await boss.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true)
  // The other checks share this shop.
  await boss.setViewportSize({ width: 1280, height: 800 })
  boss.once('dialog', (dialog) => void dialog.accept())
  await boss.getByRole('button', { name: 'Disconnect' }).click()
  await expect(boss.getByRole('heading', { name: 'Connect a provider' })).toBeVisible()
  await boss.context().close()
})
