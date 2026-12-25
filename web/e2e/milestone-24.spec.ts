import { expect, test } from '@playwright/test'
import { open, openShift, openWebShop, publishType, sandbox, signIn } from './helpers'
import { code128 } from '../src/shared/lib/code-128'

// The milestone 24 acceptance check in docs/ROADMAP.md. Five hundred products, files of other systems and every kind of
// mistake are in the server tests, in Catalog/ImportTests.

test('bars say what the standard says', () => {
  // Start, B, 1, the check sign 69, and the end.
  expect(code128('B1')?.join('')).toBe('211214' + '131123' + '123221' + '112214' + '2331112')
  // Two digits share one sign, and a last one stands alone. The check sign is 54.
  expect(code128('12345')?.join('')).toBe('211232' + '112232' + '131123' + '114131' + '213212' + '311123' + '2331112')
  expect(code128('ÁO')).toBeUndefined()
})

test('products come from a file with a mistake, and get labels that the counter reads', async ({ page, browser }) => {
  test.slow()
  const id = Date.now().toString(36).toUpperCase()
  const type = `AI - Sweets ${id}`
  await publishType(browser, type)
  await openWebShop(browser)
  await signIn(page)
  await openShift(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { name: string; attributes: { name: string; required: boolean }[] }[]
  const needed = types.find((x) => x.name === type)!.attributes.filter((a) => a.required).map((a) => a.name)
  const file = (price: string) => ({
    name: 'my old shop.csv',
    mimeType: 'text/csv',
    buffer: Buffer.from(
      [
        ['Type', 'Name', 'SKU', 'Price', 'Category', 'Stock', 'Cost', 'Online', 'Colour of my box', ...needed].join(','),
        [type, `AI - Candy ${id}`, `CANDY-${id}`, price, `AI ${id} > Sweet`, '7', '1000', 'yes', 'red', ...needed.map(() => 'AI')].join(','),
        [type, `AI - Chips ${id}`, `CHIPS-${id}`, '9000', `AI ${id}`, '3', '2000', 'yes', 'blue', ...needed.map(() => 'AI')].join(','),
      ].join('\r\n'),
    ),
  })

  await open(page, 'Import and export')
  await page.getByLabel('File with products').setInputFiles(file('cheap'))
  const row = page.getByRole('row').filter({ hasText: 'This is not a price.' })
  await expect(row).toContainText('2')
  await expect(page.getByRole('button', { name: 'Import it' })).toBeDisabled()

  await page.getByLabel('File with products').setInputFiles(file('5000'))
  await expect(page.getByText('2 new products with 2 new variants')).toBeVisible()
  await expect(page.getByLabel('Meaning of Colour of my box')).toHaveValue('')
  await page.getByLabel('Where the stock in the file is').selectOption({ label: sandbox })
  await expect(page.getByText('2 new products get their first stock')).toBeVisible()
  if (process.env.SHOTS) await page.screenshot({ path: `${process.env.SHOTS}/import.png`, fullPage: true })
  await page.getByRole('button', { name: 'Import it' }).click()
  await expect(page.getByText('2 new products with 2 variants, 0 changed.')).toBeVisible()

  // The same file again changes nothing.
  await page.getByLabel('File with products').setInputFiles(file('5000'))
  await expect(page.getByText('0 products change, 2 stay as they are')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Import it' })).toBeDisabled()

  // Labels for what is there.
  await open(page, 'Labels')
  await page.getByLabel('Find a product').fill(id)
  await page.getByLabel('Category').selectOption({ label: `AI ${id} > Sweet` })
  await page.getByLabel(`Labels for AI - Candy ${id}`).fill('41')
  // A second sheet begins after 24.
  await expect(page.locator('.label-page')).toHaveCount(2)
  await page.getByRole('button', { name: 'As many as in stock' }).click()
  await expect(page.getByRole('button', { name: 'Print 7 labels' })).toBeVisible()
  await expect(page.locator('.label').getByRole('img', { name: `CANDY-${id}` })).toHaveCount(7)
  if (process.env.SHOTS) {
    await page.getByLabel('Paper').selectOption('roll-50')
    await page.locator('.label').first().screenshot({ path: `${process.env.SHOTS}/label.png`, scale: 'device' })
    for (const paper of ['a4-24', 'a4-40', 'a4-65', 'roll-50', 'roll-35']) {
      await page.getByLabel('Paper').selectOption(paper)
      await page.pdf({ path: `${process.env.SHOTS}/labels-${paper}.pdf`, preferCSSPageSize: true, printBackground: true })
    }
  }

  // The counter finds it by its shelf, and by the code on the label.
  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('group', { name: 'Category' }).getByRole('button', { name: `AI ${id} > Sweet` }).click()
  await expect(page.getByRole('region', { name: 'Products to tap' }).getByRole('button', { name: `AI - Candy ${id}` })).toBeVisible()
  await expect(page.getByRole('region', { name: 'Products to tap' }).getByRole('button', { name: `AI - Chips ${id}` })).toHaveCount(0)
  await page.getByLabel('Scan or type').fill(`CANDY-${id}`)
  await page.getByLabel('Scan or type').press('Enter')
  await expect(page.getByText('Total: 5,000 VND')).toBeVisible()

  // Customers of the web shop find it in the same way.
  await page.goto('/products')
  const shelves = page.getByRole('group', { name: 'Category', exact: true })
  await shelves.getByRole('button', { name: `AI ${id}` }).click()
  await expect(page.getByRole('heading', { name: `AI ${id}`, level: 1 })).toBeVisible()
  await expect(page.getByText('2 products', { exact: true })).toBeVisible()
  await page.getByRole('group', { name: 'Part of the category' }).getByRole('button', { name: 'Sweet' }).click()
  await expect(page.getByText('1 product', { exact: true })).toBeVisible()
  await expect(page.getByRole('link', { name: `AI - Candy ${id}` })).toBeVisible()
  if (process.env.SHOTS) await page.screenshot({ path: `${process.env.SHOTS}/shelves.png` })
  await page.setViewportSize({ width: 390, height: 844 })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  if (process.env.SHOTS) await page.screenshot({ path: `${process.env.SHOTS}/shelves-phone.png` })

  await page.setViewportSize({ width: 390, height: 844 })
  for (const at of ['import', 'categories', 'labels', 'stock', 'sell']) {
    await page.goto(`/admin/#/${at}`)
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), at).toBe(true)
  }
})

test('a file with Vietnamese headings is understood by somebody who works in Vietnamese', async ({ page }) => {
  await signIn(page)
  await page.locator('.top').getByLabel('Language').first().selectOption({ label: 'Tiếng Việt' })
  await expect(page.locator('html')).toHaveAttribute('lang', 'vi')
  await page.goto('/admin/#/import')
  await page.getByLabel('Tệp sản phẩm').setInputFiles({ name: 'cu.csv', mimeType: 'text/csv', buffer: Buffer.from('\ufeffTên hàng;MÃ HÀNG;Giá bán;Nhom hang;Ghi chú\nAI - Trà sen;TRA-1;120.000;Trà;ngon') })
  for (const [heading, field] of Object.entries({ 'Tên hàng': 'name', 'MÃ HÀNG': 'sku', 'Giá bán': 'price', 'Nhom hang': 'category', 'Ghi chú': '' }))
    await expect(page.getByLabel(`Ý nghĩa của ${heading}`)).toHaveValue(field)
})

test('a preview always answers what was chosen last', async ({ page }) => {
  await signIn(page)
  await page.goto('/admin/#/import')
  let asked = 0
  await page.route('**/api/products/import/preview', async (route) => {
    asked++
    const answer = await route.fetch()
    // The first answer comes last.
    if (asked === 1) await new Promise((resolve) => setTimeout(resolve, 1500))
    await route.fulfill({ response: answer })
  })
  const file = { name: 'a.csv', mimeType: 'text/csv', buffer: Buffer.from('Name,SKU,Price\nAI - Never saved,NEVER-1,5000') }
  const input = page.getByLabel('File with products')
  const type = page.getByLabel('Product type of lines that name none')
  await input.setInputFiles(file)
  await type.selectOption({ index: 1 })
  await expect(page.getByLabel('Meaning of Price')).toHaveValue('price')
  await expect(page.getByRole('heading', { name: 'What happens' })).toBeVisible()
  await expect(page.getByText('There is no such product type.')).toHaveCount(0)
  await page.waitForTimeout(1500)
  await expect(page.getByText('There is no such product type.')).toHaveCount(0)

  // The same file again is a new look at the shop.
  const before = asked
  await input.setInputFiles(file)
  await expect.poll(() => asked).toBeGreaterThan(before)
  await expect(page.getByRole('heading', { name: 'What happens' })).toBeVisible()

  // Two columns one after the other keep both choices.
  await page.getByText('What the columns mean').click()
  await page.getByLabel('Meaning of Price').selectOption('')
  await page.getByLabel('Meaning of SKU').selectOption('barcode')
  await expect(page.getByLabel('Meaning of Price')).toHaveValue('')
  await expect(page.getByLabel('Meaning of SKU')).toHaveValue('barcode')
  // The server got both, too: without that column, the new product has no price.
  await expect(page.getByText('A new product needs a price.')).toBeVisible()
  await page.unrouteAll({ behavior: 'wait' })
})
