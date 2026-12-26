import { expect, test } from '@playwright/test'
import { approveAndPublish, open, openAsOwner, openShift, sandbox, signIn } from './helpers'

// The milestone 36 acceptance check in docs/ROADMAP.md. The server tests in Inventory/BatchTests let the days go by.

const day = (days: number) => new Date(Date.now() + days * 86_400_000).toISOString().slice(0, 10)

test('two batches arrive, the first to expire is sold, and the shop finds who got it', async ({ page, browser }) => {
  test.setTimeout(120_000)
  const id = Date.now().toString(36)
  const name = `AI - Yogurt ${id}`
  const sku = `YO-${id}`.toUpperCase()
  const boss = await openAsOwner(browser)
  await open(boss, 'Product types')
  await boss.getByLabel('Type name').fill(name)
  await boss.getByLabel('Stock is counted by').selectOption({ label: 'Its quantity, with batches and expiry dates, such as food' })
  await boss.getByRole('button', { name: 'Save as draft' }).click()
  await approveAndPublish(boss)
  await boss.context().close()

  await signIn(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string }[]
  await page.request.post('/api/products', { data: { productTypeId: types.find((x) => x.name === name)!.id, name, sku, price: '15000', attributes: {}, options: {} } })
  for (const [batch, days] of [['LATE', 60], ['SOON', 5]] as const) {
    await open(page, 'Receive goods')
    await page.getByLabel('Location').selectOption({ label: sandbox })
    await page.getByRole('combobox', { name: 'Product' }).selectOption({ label: `${name} (${sku})` })
    await page.getByLabel('Quantity').fill('4')
    await page.getByLabel('Cost per piece').fill('9000')
    // Nobody can forget the date.
    await expect(page.getByLabel('Expires on')).toHaveAttribute('required')
    await page.getByLabel('Expires on').fill(day(days))
    await page.getByLabel('Batch number (optional)').fill(batch)
    await page.getByRole('button', { name: 'Receive', exact: true }).click()
    await expect(page.getByText('Goods received.')).toBeVisible()
  }

  await openShift(page)
  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('searchbox', { name: 'Find a product to tap' }).fill(name)
  await page.getByRole('button', { name }).first().click()
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText('15,000 VND in cash.')).toBeVisible()

  await open(page, 'Expiry dates')
  const rows = page.getByRole('row').filter({ hasText: name })
  await expect(rows).toHaveCount(1)
  await expect(rows).toContainText('SOON')
  await expect(rows).toContainText('3')
  await expect(rows).toContainText(/[456] days left/)
  await rows.getByRole('button', { name: /^Who got/ }).click()
  await expect(page.getByRole('main').getByRole('link', { name: /^C-/ })).toHaveCount(1)
  await page.getByLabel('Show').selectOption({ label: 'All batches in stock' })
  await expect(page.getByRole('row').filter({ hasText: name })).toHaveCount(2)
  await page.getByRole('main').screenshot({ path: `${test.info().outputDir}/expiry.png` })

  // One of the later batch breaks.
  await open(page, 'Damaged or lost')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByLabel('Product').selectOption({ label: `${name} (${sku})` })
  await page.getByLabel('Batch').selectOption(await page.getByRole('option', { name: /^LATE/ }).getAttribute('value'))
  await page.getByLabel('Quantity').fill('1')
  await page.getByRole('button', { name: 'Take out of stock' }).click()
  await expect(page.getByText(/^Taken out of stock/)).toBeVisible()

  // The page learns that the first batch has expired, because a browser check cannot wait for days.
  await page.route('**/api/stock-batches?*', async (route) => {
    const answer = await route.fetch()
    const batches = (await answer.json()) as { code: string; daysLeft: number }[]
    await route.fulfill({ response: answer, json: batches.map((b) => (b.code === 'SOON' ? { ...b, daysLeft: -1 } : b)) })
  })
  await open(page, 'Expiry dates')
  await expect(rows).toContainText('Expired')
  page.on('dialog', (dialog) => void dialog.accept())
  await rows.getByRole('button', { name: /^Write off/ }).click()
  await expect(rows).toHaveCount(0)
  // The maker calls it back. It is sold out, and the shop still knows who has it.
  await page.getByLabel(/^Batch number/).fill('soon')
  await page.getByRole('button', { name: 'Find' }).click()
  await expect(rows).toContainText('Sold out')
  await rows.getByRole('button', { name: /^Who got/ }).click()
  await expect(page.getByRole('main').getByRole('link', { name: /^C-/ })).toHaveCount(1)
  // Somebody read the box again.
  await page.getByLabel(/^Batch number, for/).fill('')
  await page.getByLabel('Show').selectOption({ label: 'All batches in stock' })
  // The old list stays until the new one is there.
  await expect(rows).toContainText('LATE')
  await rows.getByRole('button', { name: /^Correct/ }).click()
  await page.getByLabel('Batch number (optional)').fill('LATE-2')
  await page.getByRole('button', { name: 'Correct it everywhere' }).click()
  await expect(rows).toContainText('LATE-2')
  await open(page, 'Stock ledger')
  await expect(page.getByRole('row').filter({ hasText: name }).nth(0)).toContainText('SOON')
  await expect(page.getByRole('row').filter({ hasText: name }).nth(1)).toContainText('LATE-2')
})
