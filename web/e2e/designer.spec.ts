import { expect, test, type Page } from '@playwright/test'
import { open, signIn } from './helpers'

// The designer: what somebody does right on the page. Publishing a design is in milestone 5 and 10.

const kinds = (page: Page) => page.frameLocator('iframe').locator('.block').evaluateAll((all) => all.map((b) => (b as HTMLElement).dataset.type))

test('somebody changes a page right where it is', async ({ page }) => {
  await signIn(page)
  await open(page, 'Design')
  const shop = page.frameLocator('iframe')
  await page.getByRole('button', { name: 'Pages', exact: true }).click()
  await page.getByRole('button', { name: 'Start from a ready page' }).click()
  await page.getByRole('button', { name: 'Shop window', exact: true }).click()
  await expect.poll(() => kinds(page)).toEqual(['hero', 'kinds', 'products', 'points'])

  // The first click chooses a block, and the next one on its words changes them.
  const title = shop.locator('.block').first().getByRole('heading').locator('[data-text=title]')
  await title.click()
  await expect(page.getByRole('heading', { name: 'Welcome' })).toBeVisible()
  await title.click()
  await page.keyboard.type('Written on the page')
  await page.keyboard.press('Enter')
  await expect(page.getByLabel('Title', { exact: true })).toHaveValue('Written on the page')
  await expect(title).toHaveText('Written on the page')
  await title.click()
  await page.keyboard.type('Never mind')
  await page.keyboard.press('Escape')
  await expect(title).toHaveText('Written on the page')

  // The tools on the block, and a new one exactly there.
  await shop.getByRole('button', { name: 'Down', exact: true }).click()
  await expect.poll(() => kinds(page)).toEqual(['kinds', 'hero', 'products', 'points'])
  await shop.getByRole('button', { name: 'Add a block above' }).click()
  await page.getByRole('button', { name: 'Divider', exact: true }).click()
  await expect.poll(() => kinds(page)).toEqual(['kinds', 'divider', 'hero', 'products', 'points'])
  await shop.getByRole('button', { name: 'Remove', exact: true }).click()
  await expect.poll(() => kinds(page)).toEqual(['kinds', 'hero', 'products', 'points'])

  // The list, with the mouse and with the keyboard.
  const grip = (await page.locator('.grip').first().boundingBox())!
  await page.mouse.move(grip.x + 5, grip.y + 20)
  await page.mouse.down()
  await page.mouse.move(grip.x + 5, grip.y + 130, { steps: 6 })
  await page.mouse.up()
  await expect.poll(() => kinds(page)).toEqual(['hero', 'products', 'kinds', 'points'])
  await page.getByRole('button', { name: 'Move block 1 down' }).focus()
  await page.keyboard.press('Enter')
  await expect.poll(() => kinds(page)).toEqual(['products', 'hero', 'kinds', 'points'])
  for (let i = 0; i < 3; i++) await page.getByRole('button', { name: 'Undo' }).click()
  await expect.poll(() => kinds(page)).toEqual(['kinds', 'divider', 'hero', 'products', 'points'])

  // Nothing is wider than the screen of a phone, and everything is still there.
  await page.setViewportSize({ width: 390, height: 844 })
  await expect(page.getByRole('button', { name: 'Save as draft' })).toBeInViewport()
  await expect(page.getByRole('button', { name: 'Ask AI', exact: true })).toBeInViewport()
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)

  await page.getByRole('link', { name: 'Leave the designer' }).click()
  await expect(page.locator('.studio')).toHaveCount(0)
})

test('ready shops and pages begin in the language of the person', async ({ page }) => {
  await signIn(page)
  await page.locator('.top').getByLabel('Language').first().selectOption({ label: 'Tiếng Việt' })
  await expect(page.locator('html')).toHaveAttribute('lang', 'vi')
  await page.goto('/admin/#/design')
  await page.getByRole('button', { name: 'Trang', exact: true }).click()
  await page.getByRole('button', { name: 'Bắt đầu từ trang có sẵn' }).click()
  await page.getByRole('button', { name: 'Thực đơn', exact: true }).click()
  await expect(page.frameLocator('iframe').getByText('Ngồi xuống đi, có ngay')).toBeVisible()
  await page.goto('/admin/#/quick-start')
  await page.getByRole('button', { name: 'Thiết lập nhà sách' }).click()
  await page.waitForURL(/configuration\/drafts/)
  const id = page.url().split('/').at(-1)!
  const draft = (await (await page.request.get(`/api/configuration/drafts/${id}`)).json()) as { problems: unknown[]; changes: { section: string; key: string; value: { title?: string; name?: string } }[] }
  expect(draft.problems).toEqual([])
  const made = draft.changes.filter((c) => c.section === 'pages' || c.section === 'productTypes').map((c) => `${c.key}: ${c.value.title ?? c.value.name}`)
  expect(made).toEqual(expect.arrayContaining(['home: Trang chủ']))
})
