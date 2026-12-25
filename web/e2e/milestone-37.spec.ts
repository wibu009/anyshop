import { expect, test } from '@playwright/test'
import { open, openAsOwner, approveAndPublish, openShift, openWebShop, sandbox, signIn } from './helpers'

// The milestone 37 acceptance check in docs/ROADMAP.md. The server tests in Orders/BundleTests and Online/PreorderTests have the edge cases.

test('a gift box takes its parts, and a book is ordered before it is there', async ({ page, browser }) => {
  test.setTimeout(180_000)
  const id = Date.now().toString(36)
  const [plain, bundle] = [`AI - Paper ${id}`, `AI - Gift ${id}`]
  const [book, pen, box, next] = [`AI - Atlas ${id}`, `AI - Pen ${id}`, `AI - Box ${id}`, `AI - Sequel ${id}`]
  await openWebShop(browser)
  const boss = await openAsOwner(browser)
  for (const [name, countedBy] of [[plain, 'Quantity'], [bundle, 'Bundle']] as const) {
    await open(boss, 'Product types')
    await boss.getByLabel('Type name').fill(name)
    await boss.getByLabel('Stock is counted by').selectOption(countedBy)
    await boss.getByRole('button', { name: 'Save as draft' }).click()
    await approveAndPublish(boss)
  }
  await boss.context().close()

  await signIn(page)
  await openShift(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string }[]
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  const create = async (name: string, type: string, price: string) =>
    (await (await page.request.post('/api/products', { data: { productTypeId: types.find((x) => x.name === type)!.id, name, sku: name.replace(/[^A-Za-z0-9]/g, ''), price, attributes: {}, options: {} } })).json()) as { id: string; slug: string | null; variants: { id: string }[] }
  const receive = async (lines: { variantId: string; quantity: string }[]) =>
    expect((await page.request.post('/api/goods-receipts', { data: { id: crypto.randomUUID(), locationId: locations.find((l) => l.name === sandbox)!.id, lines: lines.map((l) => ({ ...l, unitCost: '1000' })) } })).status()).toBe(201)
  const [atlas, stick] = [await create(book, plain, '80000'), await create(pen, plain, '10000')]
  const [gift, sequel] = [await create(box, bundle, '90000'), await create(next, plain, '100000')]
  await receive([{ variantId: atlas.variants[0]!.id, quantity: '3' }, { variantId: stick.variants[0]!.id, quantity: '5' }])

  // What is in the box.
  await page.goto(`/admin/#/products/${gift.id}`)
  const recipe = page.getByRole('form', { name: `What is in ${box}` })
  for (const [index, [name, amount]] of ([[book, '1'], [pen, '2']] as const).entries()) {
    await recipe.getByRole('button', { name: 'Add a product' }).click()
    await recipe.getByLabel('Product').nth(index).selectOption({ label: name })
    await recipe.getByLabel('How many').nth(index).fill(amount)
  }
  await recipe.getByRole('button', { name: 'Save what is in it' }).click()
  await expect(recipe.getByText('Saved.')).toBeVisible()

  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('searchbox', { name: 'Find a product to tap' }).fill(box)
  await page.getByRole('button', { name: box }).first().click()
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await page.getByRole('status').getByRole('link', { name: /^C-/ }).click()
  await expect(page.getByText(`With 1 × ${book}, 2 × ${pen}`)).toBeVisible()

  // Two books and three pens are left, which is one more box.
  const visitor = await (await browser.newContext()).newPage()
  await visitor.goto(`/product/${gift.slug ?? ''}`)
  await expect(visitor.getByText('In the box')).toBeVisible()
  await expect(visitor.getByText(`2 × ${pen}`)).toBeVisible()
  await visitor.getByRole('button', { name: 'Add to cart' }).click()
  await visitor.goto('/cart')
  await expect(visitor.getByText('90,000').first()).toBeVisible()

  // A book that comes in ten days.
  const soon = new Date(Date.now() + 10 * 86_400_000).toISOString().slice(0, 10)
  await page.goto(`/admin/#/products/${sequel.id}`)
  await page.getByLabel('Customers can order it before the goods are there').check()
  await page.getByLabel('How many can wait, of each variant').fill('5')
  await page.getByLabel('The goods should come on').fill(soon)
  await page.getByRole('button', { name: 'Save product' }).click()
  await expect(page.getByText('Saved.')).toBeVisible()
  await visitor.goto(`/product/${sequel.slug ?? ''}`)
  await expect(visitor.getByText(/^You can order it now\. It should come on/)).toBeVisible()
  await expect(visitor.getByRole('button', { name: 'Order in advance' })).toBeEnabled()
  await visitor.getByRole('main').screenshot({ path: `${test.info().outputDir}/preorder.png` })

  // Somebody calls, and agrees on a deposit.
  const writeDown = async () => {
    await open(page, 'Write down an order')
    await page.getByLabel('Find a product to tap').fill(next)
    await page.getByRole('region', { name: 'Products to tap' }).getByRole('button', { name: next }).click()
    await expect(page.getByText(`${next} is not there yet.`)).toBeVisible()
    await page.getByLabel('Where the order came from').selectOption('Phone')
    await page.getByLabel('Name', { exact: true }).fill('Lan')
    await page.getByLabel('Phone number').fill(`09${String(Date.now()).slice(-8)}`)
    await page.getByLabel('How the customer gets it').selectOption('Pick up')
    await page.getByLabel(/^Deposit in advance/).fill('30000')
    await page.getByRole('button', { name: /^Save the order for/ }).click()
  }
  await writeDown()
  await visitor.goto(await page.getByLabel(/^Send this link to the customer/).inputValue())
  await expect(visitor.getByText('Please bring the deposit of 30,000')).toBeVisible()
  await expect(visitor.getByText(/^Some of the goods are not in the shop yet/)).toBeVisible()
  await page.getByRole('status').getByRole('link', { name: /^W-/ }).click()
  await expect(page.getByText('Not paid yet')).toBeVisible()
  await expect(page.getByLabel('What the customer pays now')).toHaveValue('30000')
  await page.getByRole('button', { name: 'Take the cash' }).click()
  await expect(page.getByText('Not paid yet')).toHaveCount(0)
  // The goods are not there, so nobody can hand them over.
  await expect(page.getByText(/^Some of the goods are not there yet, or belong/)).toBeVisible()
  await page.getByRole('main').screenshot({ path: `${test.info().outputDir}/order.png` })
  await receive([{ variantId: sequel.variants[0]!.id, quantity: '1' }])
  await page.reload()
  await expect(page.getByText('70,000 VND to pay')).toBeVisible()
  await page.getByRole('button', { name: 'Take cash and hand over' }).click()
  await expect(page.getByText('Completed', { exact: true })).toBeVisible()
  await visitor.reload()
  await expect(visitor.getByRole('heading', { name: 'Everything is done' })).toBeVisible()

  // The next one pays a deposit too, and then does not want the book any more. The money goes back at the counter.
  await writeDown()
  await page.getByRole('status').getByRole('link', { name: /^W-/ }).click()
  await page.getByRole('button', { name: 'Take the cash' }).click()
  await expect(page.getByText('Not paid yet')).toHaveCount(0)
  await page.getByText('Cancel this order').click()
  await page.getByLabel('Reason. The customer sees it').fill('Changed the plan')
  await page.getByRole('button', { name: 'Cancel the order' }).click()
  await expect(page.getByRole('heading', { name: 'Pay 30,000 VND back at the counter' })).toBeVisible()
  await page.getByRole('main').screenshot({ path: `${test.info().outputDir}/pay-back.png` })
  await page.getByRole('button', { name: 'Pay back now' }).click()
  await expect(page.getByRole('heading', { name: 'Pay 30,000 VND back at the counter' })).toHaveCount(0)
  await visitor.context().close()
})
