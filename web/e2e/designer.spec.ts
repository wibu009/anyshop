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

test('what goes wrong while designing costs no work', async ({ page }) => {
  await signIn(page)
  await open(page, 'Design')
  const shop = page.frameLocator('iframe')
  const block = (n: number) => shop.locator('.block').nth(n)
  await page.getByRole('button', { name: 'Pages', exact: true }).click()
  await page.getByRole('button', { name: 'Start from a ready page' }).click()
  await page.getByRole('button', { name: 'Shop window', exact: true }).click()
  await expect.poll(() => kinds(page)).toEqual(['hero', 'kinds', 'products', 'points'])

  // A click into the words of a button sets the cursor and does not follow the link. The words are not longer than they may be.
  const button = block(0).locator('a[data-text=button]')
  await block(0).click({ position: { x: 5, y: 5 } })
  await button.click()
  await page.keyboard.type('Look at our best things and at all the others')
  await button.click()
  await page.keyboard.press('Enter')
  await expect(page.getByRole('alert')).toContainText('Only 40 letters fit here')
  await expect(button).toHaveText('Look at our best things and at all the o')

  // Undo also works while the page has the keyboard, and quick clicks never hit another block.
  await shop.getByRole('button', { name: 'Remove', exact: true }).evaluate((b: HTMLElement) => (b.click(), b.click(), b.click()))
  await expect.poll(() => kinds(page)).toEqual(['kinds', 'products', 'points'])
  await page.keyboard.press('Control+z')
  await expect.poll(() => kinds(page)).toEqual(['hero', 'kinds', 'products', 'points'])

  // A row that is let go over the preview has arrived.
  const grip = (await page.locator('.grip').first().boundingBox())!
  await page.mouse.move(grip.x + 5, grip.y + 20)
  await page.mouse.down()
  await page.mouse.move(grip.x + 700, grip.y + 75, { steps: 8 })
  await page.mouse.up()
  await expect.poll(() => kinds(page)).toEqual(['kinds', 'hero', 'products', 'points'])
  await expect(page.locator('.block-list')).not.toHaveAttribute('data-dragging')
  // The keyboard stays with the block that moves.
  await page.getByRole('button', { name: 'Move block 4 up' }).focus()
  await page.keyboard.press('Enter')
  await page.keyboard.press('Enter')
  await expect.poll(() => kinds(page)).toEqual(['kinds', 'points', 'hero', 'products'])

  // A block that is not for this screen has no tools in the corner of the shop.
  await page.locator('.block-row').first().click()
  await page.getByText('Effects', { exact: true }).click()
  await page.getByLabel('Shown on', { exact: true }).selectOption('wide')
  await page.getByRole('button', { name: 'Phone', exact: true }).click()
  await expect(page.getByText('The preview does not show this block')).toBeVisible()
  await expect(shop.locator('.box.chosen')).toBeHidden()

  // Somebody else saves the draft while a text is being written. The text stays, and the person decides.
  await page.getByRole('button', { name: 'Computer', exact: true }).click()
  await page.getByRole('button', { name: 'Save as draft' }).click()
  await page.waitForURL(/configuration\/drafts/)
  const id = page.url().split('/').at(-1)!
  await page.goto(`/admin/#/design/${id}`)
  await page.getByRole('button', { name: 'Pages', exact: true }).click()
  const title = shop.locator('.block[data-type=hero] [data-text=title]')
  await title.click()
  await title.click()
  await page.keyboard.type('Mine')
  const draft = (await (await page.request.get(`/api/configuration/drafts/${id}`)).json()) as { title: string; revision: number; changes: { section: string; key: string; value: { blocks: object[] } }[] }
  draft.changes.find((c) => c.key === 'home')!.value.blocks.unshift({ type: 'divider' })
  expect((await page.request.put(`/api/configuration/drafts/${id}`, { data: draft, headers: { Origin: new URL(page.url()).origin } })).ok()).toBe(true)
  await page.waitForTimeout(4000)
  await expect(title).toHaveText('Mine')
  await page.keyboard.press('Enter')
  await expect(page.getByText('your own work is not saved')).toBeVisible()
  await expect(title).toHaveText('Mine')
  await expect.poll(() => kinds(page)).toEqual(['kinds', 'points', 'hero', 'products'])
  await page.getByRole('button', { name: 'Show the new one' }).click()
  await expect.poll(() => kinds(page)).toEqual(['divider', 'kinds', 'points', 'hero', 'products'])

  // A draft that is closed cannot change, and says so.
  const { revision } = (await (await page.request.get(`/api/configuration/drafts/${id}`)).json()) as { revision: number }
  expect((await page.request.post(`/api/configuration/drafts/${id}/discard`, { data: { revision }, headers: { Origin: new URL(page.url()).origin } })).ok()).toBe(true)
  await page.goto('/admin/#/home')
  await page.goto(`/admin/#/design/${id}`)
  await expect(page.getByText('so it cannot change any more')).toBeVisible()
})

test('a start page that nobody designed yet can be changed like every other one', async ({ page }) => {
  await signIn(page)
  await page.route('**/api/configuration', async (route) => {
    const answer = await route.fetch()
    const all = (await answer.json()) as { sections: { pages?: Record<string, unknown> } }
    delete all.sections.pages?.home
    await route.fulfill({ response: answer, json: all })
  })
  await open(page, 'Design')
  const shop = page.frameLocator('iframe')
  await expect.poll(async () => (await kinds(page)).slice(0, 2)).toEqual(['hero', 'products'])
  await expect(page.getByRole('button', { name: 'Save as draft' })).toBeDisabled()
  await shop.locator('.block').first().click({ position: { x: 5, y: 5 } })
  await shop.getByRole('button', { name: 'Copy', exact: true }).click()
  await expect.poll(async () => (await kinds(page)).slice(0, 3)).toEqual(['hero', 'hero', 'products'])
  await shop.getByRole('button', { name: 'Remove', exact: true }).click()
  await expect.poll(async () => (await kinds(page)).slice(0, 2)).toEqual(['hero', 'products'])
  await page.keyboard.press('Control+z')
  await page.keyboard.press('Control+z')
  await expect.poll(async () => (await kinds(page)).slice(0, 2)).toEqual(['hero', 'products'])
  await expect(page.getByRole('button', { name: 'Save as draft' })).toBeDisabled()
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

  // Choices of a product type are in the products. A shop that has the type keeps its own ones, whatever language somebody uses.
  await page.route('**/api/configuration', async (route) => {
    const answer = await route.fetch()
    const all = (await answer.json()) as { sections: Record<string, Record<string, unknown>> }
    all.sections.productTypes = { ...all.sections.productTypes, book: { name: 'Book' } }
    await route.fulfill({ response: answer, json: all })
  })
  await page.goto('/admin/#/quick-start')
  await page.getByRole('button', { name: 'Thiết lập nhà sách' }).click()
  await page.waitForURL((url) => /configuration\/drafts/.test(url.href) && !url.href.endsWith(id))
  const again = (await (await page.request.get(`/api/configuration/drafts/${page.url().split('/').at(-1)}`)).json()) as typeof draft
  expect(again.changes.filter((c) => c.section === 'productTypes').map((c) => c.key)).not.toContain('book')
})
