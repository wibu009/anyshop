import { expect, test } from '@playwright/test'
import { owner } from '../playwright.config'
import { confirmWithPassword, open, openAsOwner, publishType, sandbox, signIn } from './helpers'

// The milestone 7 acceptance check in docs/ROADMAP.md, as far as people see it. The limits and what the worker cannot
// reach are in the server tests, in Identity/AiWorkerTests.

test('a worker suggests what to reorder, a person decides, and too much work locks it', async ({ browser, page, playwright, baseURL }) => {
  const id = Date.now().toString(36)
  await publishType(browser, `AI - Stationery ${id}`)

  // The AI account adds the goods.
  await signIn(page)
  const types = (await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]
  const type = types.find((t) => t.name === `AI - Stationery ${id}`)!
  const product = (await (
    await page.request.post('/api/products', {
      data: {
        productTypeId: type.id, name: `AI - Pencil ${id}`, sku: `PEN-${id}`, price: '5000',
        attributes: Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI'])), options: {},
      },
    })
  ).json()) as { variants: { id: string }[] }
  const variantId = product.variants[0]!.id
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  const locationId = locations.find((l) => l.name === sandbox)!.id
  const received = await page.request.post('/api/goods-receipts', {
    data: { id: crypto.randomUUID(), locationId, lines: [{ variantId, quantity: '3', unitCost: '2000' }] },
  })
  expect(received.status()).toBe(201)

  // A person hires the worker, with few requests, so it goes over the limit soon.
  const boss = await openAsOwner(browser)
  await open(boss, 'AI')
  await boss.getByRole('button', { name: 'Add an AI: Suggest what to order again' }).click()
  await boss.getByLabel('Name', { exact: true }).fill(`AI - Buyer ${id}`)
  await boss.getByText('Limits', { exact: true }).first().click()
  await boss.getByLabel('Requests in an hour').first().fill('3')
  await boss.getByRole('button', { name: 'Create its key' }).click()
  await confirmWithPassword(boss, owner.password)
  const key = await boss.getByTestId('new-key').textContent()

  const worker = await playwright.request.newContext({ baseURL, extraHTTPHeaders: { Authorization: `Bearer ${key}` } })
  expect(await (await worker.get('/api/work/reorder')).text()).toContain('You are the reorder worker')
  expect(JSON.stringify(await (await worker.get('/api/work/reorder/stock?days=30')).json())).not.toContain('price')
  const suggested = await worker.post('/api/work/reorder/suggestions', {
    data: { suggestions: [{ variantId, locationId, quantity: '20', reason: 'Only 3 are left.' }] },
  })
  expect(suggested.status()).toBe(204)
  expect((await worker.get('/api/work/reorder')).status()).toBe(401)

  await open(boss, 'What to reorder')
  const row = boss.getByRole('row', { name: `AI - Pencil ${id}` })
  await expect(row).toContainText('Only 3 are left.')
  await row.getByRole('button', { name: 'Accept' }).click()
  await boss.getByRole('button', { name: `AI - Pencil ${id} is ordered` }).click()
  await boss.getByText('Ordered in the last 4 weeks').click()
  await expect(boss.getByRole('listitem').filter({ hasText: `AI - Pencil ${id}` })).toContainText('20 ×')
  await open(boss, 'AI')
  const card = boss.getByRole('region', { name: `AI - Buyer ${id}` })
  await expect(card).toContainText('Locked')
  await expect(card).toContainText('more than 3 requests in an hour')
  boss.on('dialog', (question) => void question.accept())
  await card.getByRole('button', { name: `Close AI - Buyer ${id}` }).click()
  await boss.getByText(/^No longer here/).click()
  await expect(card).toContainText('Closed')
})
