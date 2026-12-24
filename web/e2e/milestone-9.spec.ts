import { readFile } from 'node:fs/promises'
import { expect, test } from '@playwright/test'
import { open, openAsOwner, openShift, publishType, sandbox, signIn } from './helpers'

// The milestone 9 acceptance check in docs/ROADMAP.md, as far as people see it. The figures and the start of the day are
// in the server tests, in Api/ReportTests.

test('a report shows what was sold, and can be downloaded', async ({ browser, page }) => {
  const id = Date.now().toString(36)
  // A name like this must not become a formula in a spreadsheet.
  const name = `=AI - Lamp ${id}`
  await publishType(browser, `AI - Light ${id}`)
  await signIn(page)
  await openShift(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]
  const type = types.find((t) => t.name === `AI - Light ${id}`)!
  const product = (await (
    await page.request.post('/api/products', {
      data: {
        productTypeId: type.id, name, sku: `LAMP-${id}`, price: '900000000', attributes: Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI'])),
        options: {},
      },
    })
  ).json()) as { variants: { id: string }[] }
  const variantId = product.variants[0]!.id
  const locationId = ((await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]).find((l) => l.name === sandbox)!.id
  const received = await page.request.post('/api/goods-receipts', {
    data: { id: crypto.randomUUID(), locationId, lines: [{ variantId, quantity: '2', unitCost: '600000000' }] },
  })
  expect(received.status()).toBe(201)
  const shift = ((await (await page.request.get('/api/cash-shifts?open=true')).json()) as { id: string; locationId: string }[]).find((s) => s.locationId === locationId)!
  const sold = await page.request.post('/api/counter-sales', {
    data: { id: crypto.randomUUID(), locationId, cashShiftId: shift.id, lines: [{ variantId, quantity: '1' }], expectedTotal: '900000000' },
  })
  expect(sold.status()).toBe(201)

  const boss = await openAsOwner(browser)
  await open(boss, 'Reports')
  const row = boss.getByRole('row', { name: `LAMP-${id}` })
  await expect(row.getByRole('cell').nth(2)).toHaveText('900,000,000')
  await expect(row.getByRole('cell').nth(3)).toHaveText('300,000,000')
  await boss.getByLabel('Time').selectOption('Last 7 days')
  const chart = boss.getByRole('img', { name: /Net sales by day/ })
  await expect(chart).toBeVisible()
  await chart.locator('.chart-slot').last().hover()
  await expect(chart.locator('.chart-tip')).toContainText('VND')
  const download = boss.waitForEvent('download')
  await boss.getByRole('button', { name: 'Download products' }).click()
  expect(await readFile(await (await download).path(), 'utf8')).toContain(`'=AI - Lamp ${id},LAMP-${id.toUpperCase()},1,900000000,300000000`)

  await boss.getByRole('combobox', { name: 'Report' }).selectOption('Stock')
  await expect(boss.getByRole('row', { name: `LAMP-${id}` }).getByRole('cell').nth(3)).toHaveText('600,000,000')
  await boss.getByRole('combobox', { name: 'Report' }).selectOption('Money')
  await expect(boss.getByRole('row', { name: /^Cash/ }).first()).toBeVisible()
  await boss.context().close()
})
