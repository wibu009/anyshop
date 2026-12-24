import { expect, test } from '@playwright/test'
import { contrast } from '../src/shop/color'
import { moods, paletteFrom, type Mood } from '../src/shop/palette'
import { cashAmounts } from '../src/features/payments/cash-amounts'
import { approveAndPublish, open, openAsOwner, openShift, publishType, sandbox, signIn } from './helpers'

// The milestone 10 acceptance check in docs/ROADMAP.md.

test('somebody in a hurry and somebody who likes to play both get their shop', async ({ browser, page }) => {
  test.slow()
  await signIn(page)
  await open(page, 'Design')
  const shop = page.frameLocator('iframe')

  // Two clicks: a look and a start page.
  await page.getByRole('button', { name: 'Playroom' }).click()
  await page.getByRole('button', { name: 'Pages', exact: true }).click()
  await expect(async () => {
    if (!(await page.getByRole('button', { name: /^Playground/ }).isVisible())) await page.getByText('Start from a ready page').click()
    await page.getByRole('button', { name: /^Playground/ }).click({ timeout: 1000 })
  }).toPass()
  await expect(shop.getByText('New every week')).toBeVisible()

  // A sticker follows the mouse, and the form knows where it is. Every run drags it to another place, so there is always
  // something to publish.
  const sticker = shop.locator('.piece[data-what=sticker]')
  const before = (await sticker.boundingBox())!
  await page.mouse.move(before.x + before.width / 2, before.y + before.height / 2)
  await page.mouse.down()
  await page.mouse.move(before.x + before.width / 2 - 75 - (Date.now() % 60), before.y + before.height / 2 + 30, { steps: 5 })
  await page.mouse.up()
  await expect.poll(async () => Math.round((await sticker.boundingBox())!.x - before.x)).toBeLessThan(-70)
  await page.getByRole('button', { name: 'Undo' }).click()
  await expect.poll(async () => Math.abs((await sticker.boundingBox())!.x - before.x)).toBeLessThan(3)
  await page.getByRole('button', { name: 'Redo' }).click()

  // Fields that do not belong to a choice stay away.
  await sticker.click()
  await expect(page.getByRole('heading', { name: 'Free canvas' })).toBeVisible()

  await page.getByRole('button', { name: 'Look', exact: true }).click()
  const accent = () => shop.locator('.shop').evaluate((e) => getComputedStyle(e).getPropertyValue('--accent'))
  const old = await accent()
  await page.getByRole('button', { name: 'Surprise me' }).click()
  await expect.poll(accent).not.toBe(old)
  await page.getByRole('button', { name: 'Undo' }).click()
  await expect.poll(accent).toBe(old)

  await page.getByRole('button', { name: 'Save as draft' }).click()
  await expect(page.getByRole('heading', { name: 'Decide' })).toBeVisible()
  const address = page.url()
  const boss = await openAsOwner(browser)
  await boss.goto(address)
  await approveAndPublish(boss)

  // Only people with an account see a shop that is not open yet.
  await boss.goto('/')
  await expect(boss.getByText('New every week')).toBeVisible()
  await expect(boss.getByRole('timer')).toHaveCount(0)
  await boss.setViewportSize({ width: 390, height: 800 })
  expect(await boss.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  await boss.context().close()
})

test('whatever color somebody chooses, everything can be read', () => {
  for (let hue = 0; hue < 360; hue += 12) {
    for (const [lightness, strength] of [[8, 90], [50, 100], [50, 25], [92, 80]] as const) {
      const color = `#${[0, 8, 4].map((n) => {
        const k = (n + hue / 30) % 12
        const a = (strength / 100) * Math.min(lightness / 100, 1 - lightness / 100)
        return Math.round(255 * (lightness / 100 - a * Math.max(-1, Math.min(k - 3, 9 - k, 1)))).toString(16).padStart(2, '0')
      }).join('')}`
      for (const mood of Object.keys(moods) as Mood[]) {
        const c = paletteFrom(color, mood) as Record<string, string>
        // The background of some blocks: a little of the accent on the page.
        c.tint = `#${[1, 3, 5].map((i) => Math.round(parseInt(c.accent!.slice(i, i + 2), 16) * 0.12 + parseInt(c.page!.slice(i, i + 2), 16) * 0.88).toString(16).padStart(2, '0')).join('')}`
        for (const [text, background] of [['text', 'page'], ['text', 'surface'], ['muted', 'page'], ['muted', 'surface'], ['accent', 'page'], ['onAccent', 'accent'], ['highlight', 'surface'], ['text', 'tint'], ['muted', 'tint'], ['accent', 'tint'], ['highlight', 'tint'], ['headerText', 'headerBackground'], ['footerText', 'footerBackground']]) {
          expect(contrast(c[text!]!, c[background!]!), `${color} ${mood}: ${text} on ${background}`).toBeGreaterThanOrEqual(4.5)
        }
      }
    }
  }
})

test('the till offers amounts that people really hand over', () => {
  expect(cashAmounts('265000')).toEqual(['265000', '270000', '280000', '300000'])
  expect(cashAmounts('12.5')).toEqual(['12.5', '13', '14', '15'])
  for (const total of ['1', '999', '80000', '9999999', '0.01']) {
    for (const amount of cashAmounts(total)) expect(Number(amount)).toBeGreaterThanOrEqual(Number(total))
  }
  expect(cashAmounts('0')).toEqual([])
})

test('a scanner never presses a button, and Enter never takes the money', async ({ browser, page }) => {
  const id = Date.now().toString(36)
  await publishType(browser, `AI - Till ${id}`)
  await signIn(page)
  await openShift(page)
  const type = ((await (await page.request.get('/api/product-types')).json()) as { id: string; name: string; attributes: { key: string; required: boolean }[] }[]).find((t) => t.name === `AI - Till ${id}`)!
  const locationId = ((await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]).find((l) => l.name === sandbox)!.id
  for (const name of ['Tapped', 'Scanned']) {
    const attributes = Object.fromEntries(type.attributes.filter((a) => a.required).map((a) => [a.key, 'AI']))
    const reply = await page.request.post('/api/products', { data: { productTypeId: type.id, name: `AI - ${name} ${id}`, sku: `${name}-${id}`, price: '10000', attributes, options: {} } })
    const variantId = ((await reply.json()) as { variants: { id: string }[] }).variants[0]!.id
    await page.request.post('/api/goods-receipts', { data: { id: crypto.randomUUID(), locationId, lines: [{ variantId, quantity: '9', unitCost: '5000' }] } })
  }

  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByLabel('Find a product to tap').fill(`Tapped ${id}`)
  await page.locator('.tile').click()
  // The scanner types as if it were a keyboard, while the tile still has the focus.
  await page.keyboard.type(`Scanned-${id}`)
  await page.keyboard.press('Enter')
  await expect(page.getByLabel(`Quantity of AI - Scanned ${id}`)).toHaveValue('1')
  await expect(page.getByLabel(`Quantity of AI - Tapped ${id}`)).toHaveValue('1')
  await page.getByRole('button', { name: `One more of AI - Tapped ${id}` }).click()
  await page.keyboard.type(`Scanned-${id}`)
  await page.keyboard.press('Enter')
  await expect(page.getByLabel(`Quantity of AI - Scanned ${id}`)).toHaveValue('2')
  await expect(page.getByLabel(`Quantity of AI - Tapped ${id}`)).toHaveValue('2')

  // Enter in a field takes the only product that fits, or does nothing.
  await expect(page.getByText('Total: 40,000 VND')).toBeVisible()
  await page.getByLabel('Find a product to tap').fill(`Tapped ${id}`)
  await page.getByLabel('Find a product to tap').press('Enter')
  await expect(page.getByText('Total: 50,000 VND')).toBeVisible()
  await page.getByLabel(`Quantity of AI - Tapped ${id}`).press('Enter')
  await page.getByLabel('Cash received').press('Enter')
  await expect(page.getByText('Sold.')).toHaveCount(0)
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText('Sold.')).toBeVisible()
})
