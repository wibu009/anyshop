import { expect, test } from '@playwright/test'
import { execFileSync } from 'node:child_process'
import { existsSync } from 'node:fs'
import { owner } from '../playwright.config'
import { approveAndPublish, confirmWithPassword, open, openAsOwner, signIn } from './helpers'

// The milestone 12 acceptance check in docs/ROADMAP.md. What a worker may not do is in the server tests, in
// Storefront/AiDesignTests. Here the test plays the AI.

test('a person wishes, watches the AI change the draft, and publishes it', async ({ browser, page, playwright, baseURL }, info) => {
  test.slow()
  const id = Date.now().toString(36)
  const boss = await openAsOwner(browser)
  await open(boss, 'AI')
  await boss.getByRole('button', { name: 'Add an AI: Design the web shop' }).click()
  await boss.getByRole('button', { name: 'On your computer' }).click()
  await boss.getByLabel('Name', { exact: true }).fill(`AI - Designer ${id}`)
  await boss.getByRole('button', { name: 'Create its key' }).click()
  await confirmWithPassword(boss, owner.password)
  const key = await boss.getByTestId('new-key').textContent()
  const worker = await playwright.request.newContext({ baseURL, extraHTTPHeaders: { Authorization: `Bearer ${key}` } })

  await signIn(page)
  await open(page, 'Design')
  await page.getByRole('button', { name: 'Ask AI' }).click()
  // There is no draft yet, so one begins with the wish.
  await page.getByLabel('What should change?').fill('Say hello to our customers right at the top')
  await page.getByRole('button', { name: 'Ask', exact: true }).click()
  await expect(page.getByText('Waiting for the AI')).toBeVisible()

  const { wish } = (await (await worker.post('/api/work/design/next', { data: {} })).json()) as { wish: { id: string; text: string } }
  expect(wish.text).toBe('Say hello to our customers right at the top')
  await expect(page.getByText('The AI works on it')).toBeVisible()
  const design = (await (await worker.get(`/api/work/design/wishes/${wish.id}`)).json()) as { revision: number; look: string; design: { pages: { home?: object } } }
  const hello = { type: 'hero', title: `Hello ${id}` }
  const edits = design.design.pages.home ? { path: 'blocks/+0', value: hello } : { value: { title: 'Home', blocks: [hello] } }
  const edit = await worker.post(`/api/work/design/wishes/${wish.id}/edits`, { data: { revision: design.revision, edits: [{ section: 'pages', key: 'home', ...edits }] } })
  expect(await edit.json()).toMatchObject({ revision: design.revision + 1, problems: [] })

  // The person did nothing, and sees it.
  await expect(page.frameLocator('iframe').getByText(`Hello ${id}`).first()).toBeVisible()
  await worker.post(`/api/work/design/wishes/${wish.id}/done`, { data: { answer: 'There is a greeting now.' } })
  await expect(page.getByText('There is a greeting now.')).toBeVisible()
  // What the AI did can be undone like everything else.
  await page.getByRole('button', { name: 'Undo' }).click()
  await expect(page.frameLocator('iframe').getByText(`Hello ${id}`)).toHaveCount(0)
  await page.getByRole('button', { name: 'Redo' }).click()

  // The AI sees what it did, without an account, and with the script that takes the pictures.
  const visitor = await browser.newPage()
  await visitor.goto(design.look)
  await expect(visitor.getByText(`Hello ${id}`).first()).toBeVisible()
  await expect(visitor.getByText('only people with this link see it')).toBeVisible()
  const folder = info.outputPath('look')
  const look = (address: string) => execFileSync('node', ['../ops/look.mjs', address, folder], { env: { ...process.env, ANYSHOP_WEB: baseURL }, stdio: 'pipe' }).toString()
  expect(look(design.look)).toContain('phone.png')
  expect(existsSync(`${folder}/computer.png`)).toBe(true)
  expect(() => look(`${baseURL}/admin/`)).toThrow('not a link to a draft')

  // Published, the link shows nothing any more.
  await page.getByRole('button', { name: 'Ask AI' }).click()
  await boss.goto(page.url().replace('#/design/', '#/configuration/drafts/'))
  await approveAndPublish(boss)
  await visitor.goto(design.look)
  await visitor.reload()
  await expect(visitor.getByRole('heading', { name: 'This link has ended' })).toBeVisible()
  // The web shop of this test is still closed for visitors.
  await boss.goto('/')
  await expect(boss.getByText(`Hello ${id}`).first()).toBeVisible()
})

test('work that is not saved survives a change of the AI', async ({ page }) => {
  const id = Date.now().toString(36)
  await signIn(page)
  const made = await page.request.post('/api/configuration/drafts', { data: { title: `AI - two ${id}`, changes: [{ section: 'pages', key: `ai-${id}`, value: { title: 'Mine', blocks: [] } }] } })
  const draft = (await made.json()) as { id: string }
  await page.goto(`/admin/#/design/${draft.id}`)
  await page.getByRole('button', { name: 'Pages', exact: true }).click()
  await page.getByLabel('Page', { exact: true }).selectOption(`ai-${id}`)
  await page.getByRole('button', { name: 'About this page' }).click()
  await page.getByLabel('Title', { exact: true }).fill('My own title')
  const other = await page.request.put(`/api/configuration/drafts/${draft.id}`, { data: { title: 'x', revision: 1, changes: [{ section: 'pages', key: `ai-${id}`, value: { title: 'From somebody else', blocks: [] } }] } })
  expect(other.status()).toBe(200)
  await expect(page.getByText('your own work is not saved')).toBeVisible()
  await expect(page.getByLabel('Title', { exact: true })).toHaveValue('My own title')
  await page.getByRole('button', { name: 'Show the new one' }).click()
  await expect(page.getByLabel('Title', { exact: true })).toHaveValue('From somebody else')
  await page.getByRole('button', { name: 'Undo' }).click()
  await expect(page.getByLabel('Title', { exact: true })).toHaveValue('My own title')

  // The person leaves without saving, and somebody else goes on. Coming back, nothing gets lost in silence.
  await page.goto('/admin/#/orders')
  await expect(page.getByRole('heading', { name: 'Orders' })).toBeVisible()
  const third = await page.request.put(`/api/configuration/drafts/${draft.id}`, { data: { title: 'x', revision: 2, changes: [{ section: 'pages', key: `ai-${id}`, value: { title: 'Even newer', blocks: [] } }] } })
  expect(third.status()).toBe(200)
  await page.goto(`/admin/#/design/${draft.id}`)
  await expect(page.getByText('your own work is not saved')).toBeVisible()
  await page.getByRole('button', { name: 'Save as draft' }).click()
  await expect(page.getByRole('button', { name: 'Save my work as a new draft' })).toBeVisible()
  const kept = (await (await page.request.get(`/api/configuration/drafts/${draft.id}`)).json()) as { changes: { value: { title: string } }[] }
  expect(kept.changes[0]!.value.title).toBe('Even newer')
})
