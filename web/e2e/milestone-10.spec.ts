import { expect, test } from '@playwright/test'
import { contrast } from '../src/shop/color'
import { moods, paletteFrom, type Mood } from '../src/features/design/palette'
import { cashAmounts } from '../src/features/orders/cash-amounts'
import { approveAndPublish, open, openAsOwner, signIn } from './helpers'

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

  // A sticker follows the mouse, and the form knows where it is.
  const sticker = shop.locator('.piece[data-what=sticker]')
  const before = (await sticker.boundingBox())!
  await page.mouse.move(before.x + before.width / 2, before.y + before.height / 2)
  await page.mouse.down()
  await page.mouse.move(before.x + before.width / 2 - 80, before.y + before.height / 2 + 30, { steps: 5 })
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
        for (const [text, background] of [['text', 'page'], ['text', 'surface'], ['muted', 'page'], ['muted', 'surface'], ['accent', 'page'], ['onAccent', 'accent'], ['highlight', 'surface'], ['headerText', 'headerBackground'], ['footerText', 'footerBackground']]) {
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
