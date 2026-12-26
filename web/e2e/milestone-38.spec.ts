import { expect, test } from '@playwright/test'
import { approveAndPublish, open, openAsOwner, openShift, sandbox, signIn } from './helpers'

// The milestone 38 acceptance check in docs/ROADMAP.md. The server tests in Orders/RepairTests have the edge cases.

test('a phone is repaired for free, and a laptop for money', async ({ page, browser }) => {
  test.setTimeout(180_000)
  const id = Date.now().toString(36)
  const [phones, parts, labor] = [`AI - Phones ${id}`, `AI - Parts ${id}`, `AI - Work ${id}`]
  const [phone, screen, work] = [`AI - Mobile ${id}`, `AI - Screen ${id}`, `AI - Repair work ${id}`]
  const serial = `SN${id}`.toUpperCase()
  const boss = await openAsOwner(browser)
  for (const [name, countedBy, months] of [[phones, 'Serial', '12'], [parts, 'Quantity', '0'], [labor, 'None', '0']] as const) {
    await open(boss, 'Product types')
    await boss.getByLabel('Type name').fill(name)
    await boss.getByLabel('Stock is counted by').selectOption(countedBy)
    await boss.getByLabel('Months of warranty (0 for none)').fill(months)
    await boss.getByRole('button', { name: 'Save as draft' }).click()
    await approveAndPublish(boss)
  }
  const turn = async (value: 'true' | 'false') => {
    await open(boss, 'Shop settings')
    // The set-up for a phone shop turns them on as well.
    if ((await boss.getByLabel(/^Repairs/).inputValue()) === value) return
    await boss.getByLabel(/^Repairs/).selectOption(value)
    await boss.getByRole('button', { name: 'Save as draft' }).click()
    await approveAndPublish(boss)
  }
  await turn('true')

  await signIn(page)
  await openShift(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string }[]
  const locationId = ((await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]).find((l) => l.name === sandbox)!.id
  const create = async (name: string, type: string, price: string) =>
    ((await (await page.request.post('/api/products', { data: { productTypeId: types.find((x) => x.name === type)!.id, name, sku: name.replace(/[^A-Za-z0-9]/g, ''), price, attributes: {}, options: {} } })).json()) as { variants: { id: string }[] }).variants[0]!.id
  const [mobile, glass] = [await create(phone, phones, '5000000'), await create(screen, parts, '900000')]
  await create(work, labor, '200000')
  const receive = async (line: object) => expect((await page.request.post('/api/goods-receipts', { data: { id: crypto.randomUUID(), locationId, lines: [line] } })).status()).toBe(201)
  await receive({ variantId: mobile, serials: [serial], unitCost: '3000000' })
  await receive({ variantId: glass, quantity: '2', unitCost: '400000' })
  expect((await page.request.post('/api/counter-sales', { data: { id: crypto.randomUUID(), locationId, expectedTotal: '5000000', lines: [{ variantId: mobile, serial }] } })).status()).toBe(201)

  // The phone comes back with a broken screen.
  await page.reload()
  await open(page, 'Repairs')
  await page.getByLabel(/^Is it under warranty/).fill(serial.toLowerCase())
  await page.getByRole('button', { name: 'Look it up' }).click()
  await expect(page.getByText(/^Warranty until/)).toBeVisible()
  await page.getByRole('button', { name: `Take in ${phone}` }).click()
  const intake = page.getByRole('form', { name: 'Take something in' })
  await intake.getByLabel('Location').selectOption({ label: sandbox })
  await expect(intake.getByLabel('The shop repairs it for free')).toBeChecked()
  await intake.getByLabel('Name of the customer').fill('Lan')
  await intake.getByLabel('Phone number of the customer').fill('0912345678')
  await intake.getByLabel('What is wrong').fill('The screen is broken')
  await page.getByRole('main').screenshot({ path: `${test.info().outputDir}/intake.png` })
  await intake.getByRole('button', { name: 'Take it in' }).click()

  const link = await page.getByLabel(/^With this link/).inputValue()
  await page.emulateMedia({ media: 'print' })
  await expect(page.getByRole('article', { name: 'Slip' })).toContainText('The screen is broken')
  await expect(page.getByRole('heading', { name: 'How far is it?' })).toBeHidden()
  await page.screenshot({ path: `${test.info().outputDir}/slip.png` })
  await page.emulateMedia({ media: 'screen' })
  const visitor = await (await browser.newContext({ viewport: { width: 390, height: 800 } })).newPage()
  await visitor.goto(link)
  await expect(visitor.getByRole('heading', { name: 'We have it', level: 1 })).toBeVisible()
  await expect(visitor.getByText('Nothing, it is under warranty')).toBeVisible()

  await page.getByText('Use parts from the stock that').click()
  await page.getByLabel('Product').selectOption({ label: `${screen} (${screen.replace(/[^A-Za-z0-9]/g, '').toUpperCase()})` })
  await page.getByLabel('Quantity').fill('1')
  await page.getByRole('button', { name: 'Use it' }).click()
  await expect(page.getByText(`1 × ${screen}`)).toBeVisible()
  await page.getByLabel('What happens now').selectOption('Ready')
  await page.getByLabel(/^Words for the customer/).first().fill('It has a new screen')
  await page.getByRole('button', { name: 'Save the step' }).click()
  await page.getByRole('button', { name: 'Hand it over for free' }).click()
  await expect(page.getByRole('heading', { level: 1 })).toContainText('Handed over')
  await page.getByRole('main').screenshot({ path: `${test.info().outputDir}/done.png` })
  await visitor.reload()
  await expect(visitor.getByRole('heading', { name: 'You have it back', level: 1 })).toBeVisible()
  await expect(visitor.getByText('It has a new screen')).toBeVisible()

  // A laptop from another shop. The customer agrees with the price at home, and pays at the counter.
  await open(page, 'Repairs')
  await intake.getByLabel('Location').selectOption({ label: sandbox })
  await intake.getByLabel('What it is').fill('Laptop, silver')
  await intake.getByLabel('Name of the customer').fill('Minh')
  await intake.getByLabel('Phone number of the customer').fill('0987654321')
  await intake.getByLabel('What is wrong').fill('It does not start')
  await intake.getByRole('button', { name: 'Take it in' }).click()
  await visitor.goto('about:blank')
  await visitor.goto(await page.getByLabel(/^With this link/).inputValue())
  await page.getByLabel('What happens now').selectOption('WaitingForCustomer')
  await page.getByLabel(/^About what it costs/).fill('200000')
  await page.getByRole('button', { name: 'Save the step' }).click()
  await expect(page.getByRole('heading', { level: 1 })).toContainText('Waiting for the customer')
  await visitor.reload()
  await expect(visitor.getByRole('heading', { name: 'Shall we repair it for about 200,000 VND?' })).toBeVisible()
  await visitor.screenshot({ path: `${test.info().outputDir}/question.png` })
  await visitor.getByRole('button', { name: 'Yes, repair it' }).click()
  await expect(visitor.getByRole('heading', { name: 'We are working on it', level: 1 })).toBeVisible()
  await visitor.context().close()

  await page.reload()
  await page.getByLabel('What happens now').selectOption('Ready')
  await page.getByRole('button', { name: 'Save the step' }).click()
  await page.getByRole('link', { name: 'Take the money and hand it over' }).click()
  await expect(page.getByText(/^This sale pays for repair R-/)).toBeVisible()
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('searchbox', { name: 'Find a product to tap' }).fill(work)
  await page.getByRole('button', { name: work }).first().click()
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText(/^Sold\. Order C-/)).toBeVisible()
  await page.getByRole('link', { name: /^R-/ }).click()
  await expect(page.getByRole('heading', { level: 1 })).toContainText('Handed over')
  await expect(page.getByRole('link', { name: /^C-/ })).toBeVisible()

  // The warranty of the phone goes on, so the page stays. It only takes in what is under warranty.
  await turn('false')
  await boss.context().close()
  await page.reload()
  await open(page, 'Repairs')
  await expect(page.getByText(/^The shop only takes in what is under warranty/)).toBeVisible()
  await expect(intake).toHaveCount(0)
})
