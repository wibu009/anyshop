import { expect, test } from '@playwright/test'
import { eventIdeas, lookOver, windowOf } from '../src/features/design/events'
import { lunarDate } from '../src/features/design/lunar'
import { percentOff } from '../src/shared/lib/amounts'
import { setShopFormat } from '../src/shared/lib/format'
import { fromWall } from '../src/shared/lib/shop-time'
import { approveAndPublish, open, openAsOwner, publishType, signIn } from './helpers'

// The milestone 11 acceptance check in docs/ROADMAP.md, as far as people see it. The exact moments are in the server
// tests, in Storefront/EventTests.

test('an event dresses the shop, and removing it brings the normal look back', async ({ browser, page }) => {
  test.slow()
  const id = Date.now().toString(36)
  await publishType(browser, `AI - Gift ${id}`)
  await signIn(page)
  const type = ((await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]).find((t) => t.name === `AI - Gift ${id}`)!
  const attributes = Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI']))
  expect((await page.request.post('/api/products', { data: { productTypeId: type.id, name: `AI - Gift ${id}`, sku: `GIFT-${id}`, price: '50000', attributes, options: {} } })).status()).toBe(201)
  await open(page, 'Design')
  await page.getByRole('button', { name: 'Events', exact: true }).click()
  // Only one event can happen at a time, and an earlier run that failed may have left one.
  const old = page.getByRole('button', { name: /^AI - Winter/ })
  while ((await old.count()) > 0) {
    await old.first().click()
    await page.getByRole('button', { name: 'Remove this event' }).click()
  }
  await page.getByRole('button', { name: 'Add an event' }).click()
  await page.getByRole('button', { name: 'Christmas' }).click()
  await page.getByLabel('Name', { exact: true }).fill(`AI - Winter ${id}`)
  // The preview shows it at once, although it is far away.
  const shop = page.frameLocator('iframe')
  await expect(shop.locator('.falling[data-what=snow]')).toHaveCount(1)
  await expect(shop.getByText('Order until December 22')).toBeVisible()

  // This one is going on now.
  const local = (days: number) => new Date(Date.now() + days * 86_400_000 - new Date().getTimezoneOffset() * 60_000).toISOString().slice(0, 16)
  await page.getByLabel('Ends').fill(local(-60))
  await expect(page.getByText('It has to end after it starts.')).toBeVisible()
  await page.getByLabel('Starts').fill(local(-1))
  await page.getByLabel('Ends').fill(local(2))
  await expect(page.getByText('It has to end after it starts.')).toHaveCount(0)

  // Everything is a fifth cheaper.
  await page.getByRole('button', { name: 'Add to lower prices' }).click()
  await expect(page.getByLabel('Kind of product', { exact: true })).toHaveValue('')
  await page.getByLabel('What gets cheaper').selectOption('product')
  await page.getByLabel('Product', { exact: true }).fill('AI - no such thing')
  await expect(page.getByText('Choose a product from the list.')).toBeVisible()
  await page.getByLabel('What gets cheaper').selectOption('everything')
  await page.getByLabel('Cheaper by').fill('20')

  // Its own start page, with a countdown that knows when the event ends.
  await page.getByRole('button', { name: 'Make another start page for this event' }).click()
  await expect(async () => {
    if (!(await page.getByRole('button', { name: /^Launch/ }).isVisible())) await page.getByText('Start from a ready page').click()
    await page.getByRole('button', { name: /^Launch/ }).click({ timeout: 1000 })
  }).toPass()
  await expect(shop.getByRole('timer')).toHaveAttribute('aria-label', /^[12] days/)

  await page.getByRole('button', { name: 'Save as draft' }).click()
  await expect(page.getByRole('heading', { name: 'Decide' })).toBeVisible()
  const address = page.url()
  const boss = await openAsOwner(browser)
  await boss.goto(address)
  await expect(boss.getByText(`AI - Winter ${id}`).first()).toBeVisible()
  await approveAndPublish(boss)
  await boss.goto('/')
  await expect(boss.getByRole('timer')).toHaveAttribute('aria-label', /^[12] days/)
  await expect(boss.locator('.falling[data-what=snow]')).toHaveCount(1)
  const list = async () => (await (await boss.request.get(`/api/web-shop/products?search=${id}&size=1`)).json()) as { products: { slug: string; price: string; regularPrice: string | null }[] }
  const product = (await list()).products[0]!
  expect(Number(product.price)).toBe(Math.round(Number(product.regularPrice) * 0.8))
  await boss.goto(`/product/${product.slug}`)
  await expect(boss.locator('.big-price s')).toBeVisible()

  await open(page, 'Design')
  await page.getByRole('button', { name: 'Events', exact: true }).click()
  await page.getByRole('button', { name: `AI - Winter ${id}` }).click()
  await page.getByRole('button', { name: 'Remove this event' }).click()
  await page.getByRole('button', { name: 'Save as draft' }).click()
  await expect(page.getByRole('heading', { name: 'Decide' })).toBeVisible()
  await boss.goto(page.url())
  await approveAndPublish(boss)
  await boss.goto('/')
  await expect(boss.locator('.shop-header')).toBeVisible()
  await expect(boss.locator('.falling')).toHaveCount(0)
  expect((await list()).products[0]!.regularPrice).toBeNull()
  await boss.context().close()
})

test('every idea for an event has days that make sense', () => {
  const now = new Date(2026, 11, 26, 15)
  for (const idea of eventIdeas) {
    const { from, to } = windowOf(idea, now)
    expect(Date.parse(from), idea.key).toBeLessThan(Date.parse(to))
    expect(Date.parse(to), idea.key).toBeGreaterThan(now.getTime())
    expect(from).toMatch(/^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$/)
  }
  const day = (key: string) => {
    const date = eventIdeas.find((i) => i.key === key)!.on(now)
    return [date.getFullYear(), date.getMonth() + 1, date.getDate()].join('-')
  }
  expect([day('lunar-new-year'), day('mid-autumn'), day('black-friday'), day('christmas')]).toEqual(['2027-2-6', '2027-9-15', '2027-11-26', '2027-12-25'])
})

test('the lunar calendar is the one of Vietnam', () => {
  const format = (date: Date) => [date.getFullYear(), date.getMonth() + 1, date.getDate()].join('-')
  const newYears = ['2020-1-25', '2021-2-12', '2022-2-1', '2023-1-22', '2024-2-10', '2025-1-29', '2026-2-17', '2027-2-6', '2028-1-26', '2029-2-13', '2030-2-2']
  expect(newYears.map((_, i) => format(lunarDate(2020 + i, 1, 1)))).toEqual(newYears)
  const midAutumns = ['2020-10-1', '2021-9-21', '2022-9-10', '2023-9-29', '2024-9-17', '2025-10-6', '2026-9-25', '2027-9-15']
  expect(midAutumns.map((_, i) => format(lunarDate(2020 + i, 8, 15)))).toEqual(midAutumns)
  // China and Vietnam had different new years in 1985 and 2007.
  expect([format(lunarDate(1985, 1, 1)), format(lunarDate(2007, 1, 1))]).toEqual(['1985-1-21', '2007-2-17'])
})

test('an event has the whole look, and nobody is promised too much', () => {
  const field = (key: string, value: unknown) => ({ key, default: value }) as never
  const fields = [field('headingCase', 'normal'), field('accent', '#000000'), field('radius', 6), field('logo', '')]
  // The capital letters of the normal look do not shine through, and the logo belongs to the shop.
  expect(lookOver({ headingCase: 'upper', logo: 'x', radius: 8 }, { accent: '#ff0000', radius: 8 }, fields)).toEqual({ headingCase: 'normal', accent: '#ff0000' })
  expect([percentOff('36000', '45000'), percentOff('74999', '99999'), percentOff('99999', '100000')]).toEqual([20, 25, 0])
})

test('the days of an event are days of the shop, wherever the person is', () => {
  const christmas = eventIdeas.find((i) => i.key === 'christmas')!
  setShopFormat({ name: '', currency: 'VND', currencyDecimals: 0, numberFormat: '1.234,56', currencyDisplay: 'Symbol', timeZone: 'Asia/Ho_Chi_Minh' })
  expect(windowOf(christmas, new Date('2027-06-01T00:00:00Z'))).toEqual({ from: '2027-12-03T17:00:00Z', to: '2027-12-25T17:00:00Z' })
  // In New York the clocks change in between.
  setShopFormat({ name: '', currency: 'USD', currencyDecimals: 2, numberFormat: '1,234.56', currencyDisplay: 'Symbol', timeZone: 'America/New_York' })
  expect([fromWall('2027-03-13T00:00'), fromWall('2027-03-15T00:00')].map((d) => d.toISOString())).toEqual(['2027-03-13T05:00:00.000Z', '2027-03-15T04:00:00.000Z'])
})
