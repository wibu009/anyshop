import { expect, test, type Browser, type Page } from '@playwright/test'
import { approveAndPublish, open, openAsOwner, openShift, sandbox, signIn } from './helpers'

// The milestone 3 acceptance check in docs/ROADMAP.md: three kinds of shops, one code base, and a shift that adds up.

const newId = () => Date.now().toString(36).toUpperCase()

/** The owner chooses a preset and publishes it, unless an earlier run did already. */
async function quickStart(browser: Browser, kind: string) {
  const page = await openAsOwner(browser)
  await open(page, 'Quick start')
  await page.getByRole('button', { name: `Set up a ${kind}` }).click()
  await expect(page.getByRole('heading', { name: 'Decide' })).toBeVisible()
  if (await page.getByRole('button', { name: 'Approve this revision' }).isEnabled()) await approveAndPublish(page)
  await page.context().close()
}

async function createProduct(page: Page, type: string, name: string, fields: Record<string, string>) {
  await open(page, 'New product')
  await page.getByLabel('Product type').selectOption({ label: type })
  await page.getByLabel('Name', { exact: true }).fill(name)
  for (const [label, value] of Object.entries(fields)) await page.getByLabel(label).fill(value)
  await page.getByRole('button', { name: 'Create product' }).click()
  await expect(page.getByText(`Created “${name}”`)).toBeVisible()
}

async function receive(page: Page, product: string, fields: Record<string, string>) {
  await open(page, 'Receive goods')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('combobox', { name: 'Product' }).selectOption({ label: product })
  for (const [label, value] of Object.entries(fields)) await page.getByLabel(label).fill(value)
  await page.getByRole('button', { name: 'Receive', exact: true }).click()
  await expect(page.getByText('Goods received.')).toBeVisible()
}

async function startSale(page: Page, ...codes: string[]) {
  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await expect(page.getByLabel('Add a product')).toContainText('in stock')
  await scan(page, ...codes)
}

/** A barcode scanner types the code and presses Enter. */
async function scan(page: Page, ...codes: string[]) {
  const field = page.getByLabel('Scan or type')
  for (const code of codes) {
    await field.fill(code)
    await field.press('Enter')
    await expect(field).toHaveValue('')
  }
}

async function completeSale(page: Page) {
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText('Sold. Order')).toBeVisible()
}

test('a book shop sells with a discount and takes books back one at a time', async ({ page, browser }) => {
  await quickStart(browser, 'book shop')
  await signIn(page)
  await openShift(page)
  const id = newId()
  await createProduct(page, 'Book', `AI - Emma ${id}`, {
    Author: 'Jane Austen', SKU: `EM-${id}`, Barcode: `978${id}`, 'Selling price': '33333',
  })
  await receive(page, `AI - Emma ${id} (EM-${id})`, { Quantity: '3', 'Cost per piece': '20000' })

  // Scanning the same book three times makes a quantity of three.
  await startSale(page, `978${id}`, `978${id}`, `em-${id}`)
  await expect(page.getByLabel(`Quantity of AI - Emma ${id}`)).toHaveValue('3')
  await page.getByLabel('Discount on everything').fill('10%')
  await page.getByLabel('Reason for the discount').fill('Three at once')
  await expect(page.getByText('Total: 89,999 VND')).toBeVisible()
  await page.getByLabel('Cash received').fill('100000')
  await completeSale(page)
  await expect(page.getByText('Give 10,001 VND back.')).toBeVisible()

  await page.getByRole('status').getByRole('link', { name: /^C-/ }).click()
  for (const amount of ['30,000', '29,999', '30,000']) {
    await page.getByLabel(`Return AI - Emma ${id}`).check()
    await page.getByLabel('How many').fill('1')
    await expect(page.getByText(`Give back: ${amount} VND`)).toBeVisible()
    await page.getByRole('button', { name: 'Take back and refund cash' }).click()
    await expect(page.getByRole('listitem').filter({ hasText: `1 × AI - Emma ${id}` }).last()).toContainText(amount)
  }
  await expect(page.getByText('Refunded', { exact: true })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Return or exchange' })).toHaveCount(0)
})

test('a clothing shop makes variants and exchanges a size', async ({ page, browser }) => {
  await quickStart(browser, 'clothing shop')
  await signIn(page)
  await openShift(page)
  const id = newId()
  const tee = `AI - Tee ${id}`
  await createProduct(page, 'Clothing', tee, {
    'Size (': 'S, M', 'Color (': 'Đỏ, Blue', SKU: `TE-${id}`, 'Selling price': '150000',
  })
  await expect(page.getByText('with 4 variants')).toBeVisible()
  await page.getByRole('link', { name: 'See it' }).click()
  for (const sku of ['S-DO', 'S-BLUE', 'M-DO', 'M-BLUE']) {
    await expect(page.getByRole('cell', { name: `TE-${id}-${sku}`, exact: true })).toBeVisible()
  }

  // One size gets its own price and barcode, and a new size arrives.
  await page.getByRole('button', { name: `Edit TE-${id}-M-DO` }).click()
  await page.getByLabel(`Price of TE-${id}-M-DO`).fill('170000')
  await page.getByLabel(`Barcode of TE-${id}-M-DO`).fill(`BC${id}`)
  await page.getByRole('button', { name: 'Save', exact: true }).click()
  await expect(page.getByRole('row', { name: `TE-${id}-M-DO` })).toContainText('170,000')
  await page.getByLabel('Size (').fill('L')
  await page.getByLabel('Color (').fill('Blue')
  await page.getByLabel('Price of the new variants').fill('150000')
  await page.getByRole('button', { name: 'Add variants' }).click()
  await expect(page.getByRole('cell', { name: `TE-${id}-L-BLUE`, exact: true })).toBeVisible()

  await receive(page, `${tee}, S, Đỏ (TE-${id}-S-DO)`, { Quantity: '2', 'Cost per piece': '90000' })
  await receive(page, `${tee}, M, Đỏ (TE-${id}-M-DO)`, { Quantity: '2', 'Cost per piece': '90000' })
  await startSale(page, `te-${id}-s-do`)
  await expect(page.getByText('Total: 150,000 VND')).toBeVisible()
  await completeSale(page)

  // The customer needs M, which costs 20,000 more.
  await page.getByRole('status').getByRole('link', { name: /^C-/ }).click()
  await page.getByLabel(`Return ${tee}`).check()
  await page.getByLabel('The customer takes something else instead').check()
  await expect(page.getByLabel('Add a product')).toContainText('in stock')
  await scan(page, `BC${id}`)
  await expect(page.getByText('To pay: 20,000 VND')).toBeVisible()
  await page.getByRole('button', { name: 'Complete exchange' }).click()
  await expect(page.getByText('Exchanged for goods from')).toBeVisible()
  await expect(page.getByRole('row', { name: /Payment Exchange/ })).toContainText('150,000 VND')
  await expect(page.getByRole('row', { name: /Payment Cash/ })).toContainText('20,000 VND')

  await open(page, 'Stock')
  const column = (await page.getByRole('columnheader').allInnerTexts()).indexOf(sandbox)
  await expect(page.getByRole('row', { name: `TE-${id}-S-DO` }).getByRole('cell').nth(column)).toHaveText('2')
  await expect(page.getByRole('row', { name: `TE-${id}-M-DO` }).getByRole('cell').nth(column)).toHaveText('1')
})

test('a phone shop follows every serial number', async ({ page, browser }) => {
  await quickStart(browser, 'phone shop')
  await signIn(page)
  await openShift(page)
  const id = newId()
  const phone = `AI - Pixel ${id}`
  await createProduct(page, 'Phone', phone, { Brand: 'Google', SKU: `PX-${id}`, 'Selling price': '9000000' })
  await receive(page, `${phone} (PX-${id})`, { 'Serial numbers': `IMEI-${id}-1\nIMEI-${id}-2`, 'Cost per piece': '7000000' })

  // A used phone gets its own price.
  await open(page, 'Stock')
  await page.getByRole('link', { name: phone }).click()
  await page.getByRole('button', { name: `Edit IMEI-${id}-2` }).click()
  await page.getByLabel(`Own price of IMEI-${id}-2`).fill('6500000')
  await page.getByLabel(`Note on IMEI-${id}-2`).fill('Small scratch')
  await page.getByRole('button', { name: `Save IMEI-${id}-2` }).click()
  await expect(page.getByRole('row', { name: `IMEI-${id}-2` })).toContainText('6,500,000')

  // The product code needs the serial number; the serial number says everything.
  await startSale(page, `PX-${id}`)
  await expect(page.getByRole('button', { name: 'Take cash and complete sale' })).toBeDisabled()
  await page.getByLabel(`Serial number of ${phone}`).fill(`imei-${id}-1`)
  await scan(page, `IMEI-${id}-2`)
  await expect(page.getByText('Total: 15,500,000 VND')).toBeVisible()

  // This kind of shop wants a reason for every discount.
  await page.getByLabel(`Discount on ${phone}`).first().fill('500000')
  await expect(page.getByText('Total: 15,000,000 VND')).toBeVisible()
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByRole('alert')).toContainText('Say why there is a discount')
  await page.getByLabel('Reason for the discount').fill('Two phones at once')
  await expect(page.getByText('Total: 15,000,000 VND')).toBeVisible()
  await completeSale(page)

  // One comes back broken: the customer gets the money, but the phone is not for sale again.
  await page.getByRole('status').getByRole('link', { name: /^C-/ }).click()
  await page.getByLabel(new RegExp(`Return .*IMEI-${id}-1`)).check()
  await page.getByLabel('Condition').selectOption('Damaged')
  await expect(page.getByText('Give back: 8,500,000 VND')).toBeVisible()
  await page.getByRole('button', { name: 'Take back and refund cash' }).click()
  await expect(page.getByRole('listitem').filter({ hasText: '(damaged)' })).toBeVisible()
  await startSale(page)
  await page.getByLabel('Scan or type').fill(`IMEI-${id}-1`)
  await page.getByLabel('Scan or type').press('Enter')
  await expect(page.getByRole('alert')).toContainText('No product in stock or on sale has this code')
})

test('a cash shift expects exactly what its sales and refunds add up to', async ({ page, browser }) => {
  await quickStart(browser, 'book shop')
  await signIn(page)
  await openShift(page)
  const id = newId()
  await createProduct(page, 'Book', `AI - Ulysses ${id}`, { Author: 'James Joyce', SKU: `UL-${id}`, 'Selling price': '80000' })
  await receive(page, `AI - Ulysses ${id} (UL-${id})`, { Quantity: '5', 'Cost per piece': '50000' })

  // A second drawer at the same location, so this test knows everything that goes through it.
  await open(page, 'Cash shifts')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByLabel('Cash register').fill(`Drawer ${id}`)
  await page.getByLabel('Cash in the drawer now').fill('100000')
  await page.getByRole('button', { name: 'Open shift' }).click()
  await expect(page.getByRole('heading', { name: `Cash shift: Drawer ${id}` })).toBeVisible()
  const shift = page.url()

  await startSale(page, `UL-${id}`, `UL-${id}`)
  await page.getByLabel('Cash register').selectOption({ label: `Drawer ${id}` })
  await expect(page.getByText('Total: 160,000 VND')).toBeVisible()
  await completeSale(page)
  await page.getByRole('status').getByRole('link', { name: /^C-/ }).click()
  await page.getByLabel(`Return AI - Ulysses ${id}`).check()
  await page.getByLabel('How many').fill('1')
  await page.getByLabel('Cash register').selectOption({ label: `Drawer ${id}` })
  await expect(page.getByText('Give back: 80,000 VND')).toBeVisible()
  await page.getByRole('button', { name: 'Take back and refund cash' }).click()
  await expect(page.getByText('1 returned')).toBeVisible()

  await page.goto(shift)
  await page.getByLabel('Kind').selectOption('Removed')
  await page.getByLabel('Amount').fill('30000')
  await page.getByLabel('Reason').fill('Coffee for everyone')
  await page.getByRole('button', { name: 'Save movement' }).click()
  await expect(page.getByRole('row', { name: 'Coffee for everyone' })).toContainText('−30,000')
  // 100,000 + 160,000 - 80,000 - 30,000
  await expect(page.locator('dd.total')).toHaveText('150,000 VND')

  page.on('dialog', (dialog) => void dialog.accept())
  await page.getByLabel('Counted cash').fill('149000')
  await page.getByRole('button', { name: 'Close shift' }).click()
  await expect(page.locator('dd.total').last()).toHaveText('-1,000 VND')
  await expect(page.getByRole('button', { name: 'Save movement' })).toHaveCount(0)
})

test('stock is counted while the shop stays open, and broken goods leave it', async ({ page, browser }) => {
  await quickStart(browser, 'book shop')
  await signIn(page)
  await openShift(page)
  const id = newId()
  const book = `AI - Walden ${id}`
  await createProduct(page, 'Book', book, { Author: 'Henry Thoreau', SKU: `WA-${id}`, 'Selling price': '80000' })

  await open(page, 'Suppliers')
  await page.getByLabel('Name', { exact: true }).fill(`AI - Supplier ${id}`)
  await page.getByRole('button', { name: 'Add supplier' }).click()
  await expect(page.getByRole('row', { name: `AI - Supplier ${id}` })).toBeVisible()
  await open(page, 'Receive goods')
  await page.getByRole('combobox', { name: 'Supplier' }).selectOption({ label: `AI - Supplier ${id}` })
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('combobox', { name: 'Product' }).selectOption({ label: `${book} (WA-${id})` })
  await page.getByLabel('Quantity').fill('10')
  await page.getByLabel('Cost per piece').fill('50000')
  await page.getByRole('button', { name: 'Receive', exact: true }).click()
  await expect(page.getByText('Goods received.')).toBeVisible()

  await open(page, 'Count stock')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('button', { name: 'Start counting' }).click()
  await expect(page.getByLabel(`Counted ${book}`)).toBeVisible()
  const count = page.url()

  await startSale(page, `WA-${id}`)
  await expect(page.getByText('Total: 80,000 VND')).toBeVisible()
  await completeSale(page)
  await page.goto(count)
  // 9 should be on the shelf after the sale, but only 7 are.
  await page.getByLabel(`Counted ${book}`).fill('7')
  await page.getByRole('button', { name: 'Finish and correct stock' }).click()
  await expect(page.getByText('Posted, started')).toBeVisible()
  await expect(page.getByRole('row', { name: book }).getByRole('cell').last()).toHaveText('-2')

  await open(page, 'Damaged or lost')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('combobox', { name: 'Product' }).selectOption({ label: `${book} (WA-${id})` })
  await page.getByLabel('Quantity').fill('1')
  await page.getByRole('button', { name: 'Take out of stock' }).click()
  await expect(page.getByText('Taken out of stock.')).toBeVisible()

  // 10 received, 1 sold, 2 missing, 1 damaged.
  await open(page, 'Stock')
  const column = (await page.getByRole('columnheader').allInnerTexts()).indexOf(sandbox)
  await expect(page.getByRole('row', { name: book }).getByRole('cell').nth(column)).toHaveText('6')
})

test('two quick scans both reach the cart, and the sale waits for them', async ({ page, browser }) => {
  await quickStart(browser, 'book shop')
  await signIn(page)
  await openShift(page)
  const id = newId()
  for (const name of ['One', 'Two']) {
    await createProduct(page, 'Book', `AI - ${name} ${id}`, { Author: 'Nobody', SKU: `${name}-${id}`, 'Selling price': '10000' })
    await receive(page, `AI - ${name} ${id} (${name.toUpperCase()}-${id})`, { Quantity: '5', 'Cost per piece': '5000' })
  }

  await startSale(page, `ONE-${id}`)
  await expect(page.getByText('Total: 10,000 VND')).toBeVisible()
  await page.route('**/api/counter-sales/scan*', async (route) => {
    await new Promise((resolve) => setTimeout(resolve, 500))
    await route.continue()
  })
  await scan(page, `ONE-${id}`, `TWO-${id}`, `NOPE-${id}`)
  await expect(page.getByRole('button', { name: 'Take cash and complete sale' })).toBeDisabled()
  await expect(page.getByText('Total: 30,000 VND')).toBeVisible()
  await expect(page.getByLabel(`Quantity of AI - One ${id}`)).toHaveValue('2')
  // A code that nobody knows stays on the screen, so the product is not forgotten.
  await expect(page.getByRole('alert')).toContainText(`NOPE-${id}: No product`)
  await completeSale(page)
})

test('cash never goes to another drawer than the screen shows', async ({ page, browser }) => {
  await quickStart(browser, 'book shop')
  await signIn(page)
  const id = newId()
  await createProduct(page, 'Book', `AI - Cash ${id}`, { Author: 'Nobody', SKU: `CA-${id}`, 'Selling price': '10000' })
  await receive(page, `AI - Cash ${id} (CA-${id})`, { Quantity: '5', 'Cost per piece': '5000' })
  const api = async (path: string, data: object) => expect((await page.request.post(`/api/${path}`, { data })).ok()).toBe(true)

  // Only one drawer is open when the page loads. Then someone closes it and opens another one.
  await openShift(page)
  const open = (await (await page.request.get('/api/cash-shifts?open=true')).json()) as { id: string; locationId: string; register: string }[]
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  const locationId = locations.find((l) => l.name === sandbox)!.id
  const shown = open.find((s) => s.locationId === locationId)!
  await startSale(page, `CA-${id}`)
  await expect(page.getByText(`Cash register: ${shown.register}`)).toBeVisible()
  await expect(page.getByText('Total: 10,000 VND')).toBeVisible()
  await api(`cash-shifts/${shown.id}/close`, { countedCash: '0' })
  await api('cash-shifts', { id: crypto.randomUUID(), locationId, register: `Next ${id}`, openingFloat: '500000' })

  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByRole('alert')).toContainText('already closed')
  await expect(page.getByText(`Cash register: Next ${id}`)).toBeVisible()
  await expect(page.getByText('Total: 10,000 VND')).toBeVisible()
  await completeSale(page)
})

test('editing a barcode on an old page does not bring an old price back', async ({ page, browser }) => {
  await quickStart(browser, 'book shop')
  await signIn(page)
  const id = newId()
  await createProduct(page, 'Book', `AI - Stale ${id}`, { Author: 'Nobody', SKU: `ST-${id}`, 'Selling price': '100000' })
  await page.getByRole('link', { name: 'See it' }).click()
  await expect(page.getByRole('row', { name: `ST-${id}` })).toContainText('100,000')
  const variantId = await page.evaluate(async () => {
    const products = (await (await fetch('/api/products')).json()) as { id: string; variants: { id: string }[] }[]
    return products.find((p) => window.location.hash.endsWith(p.id))!.variants[0]!.id
  })
  expect((await page.request.put(`/api/variants/${variantId}/price`, { data: { price: '120000' } })).ok()).toBe(true)

  await page.getByRole('button', { name: `Edit ST-${id}` }).click()
  await page.getByLabel(`Barcode of ST-${id}`).fill(`STALE${id}`)
  await page.getByRole('button', { name: 'Save', exact: true }).click()
  await expect(page.getByRole('row', { name: `ST-${id}` })).toContainText(`STALE${id}`)
  await expect(page.getByRole('row', { name: `ST-${id}` })).toContainText('120,000')
})

test('the owner decides how the shop writes amounts and what a receipt says', async ({ browser }) => {
  const page = await openAsOwner(browser)
  await openShift(page)
  await quickStart(browser, 'book shop')
  const id = newId()
  await createProduct(page, 'Book', `AI - Kim ${id}`, { Author: 'Rudyard Kipling', SKU: `KI-${id}`, 'Selling price': '1250000' })
  await receive(page, `AI - Kim ${id} (KI-${id})`, { Quantity: '1', 'Cost per piece': '50000' })

  await open(page, 'Shop settings')
  await page.getByLabel('Numbers').selectOption('1.234,56')
  await page.getByLabel(/^Currency/).selectOption('Symbol')
  await page.getByLabel('Below the shop name').fill(`1 Book Street ${id}\nPhone 0123`)
  await page.getByRole('button', { name: 'Save as draft' }).click()
  await approveAndPublish(page)
  const version = Number((await page.getByRole('link', { name: /^version \d+$/ }).innerText()).split(' ')[1])
  try {
    await startSale(page, `KI-${id}`)
    await expect(page.getByText('Total: 1.250.000 ₫')).toBeVisible()
    await completeSale(page)
    await page.getByRole('link', { name: 'Print the receipt' }).click()
    const receipt = page.getByRole('article', { name: 'Receipt' })
    await expect(receipt).toContainText(`1 Book Street ${id}`)
    await expect(receipt.getByRole('row', { name: 'Total' })).toContainText('1.250.000 ₫')
    await expect(receipt).toContainText('Books can be returned within 7 days')
  } finally {
    // The other checks read amounts in the usual format.
    await page.goto(`/admin/#/configuration/versions/${version - 1}`)
    await page.getByRole('button', { name: `Roll back to version ${version - 1}` }).click()
    await expect(page.getByText(`Rolled back to version ${version - 1}.`)).toBeVisible()
  }
})
