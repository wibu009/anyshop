import { expect, test } from '@playwright/test'
import { owner } from '../playwright.config'
import { approveAndPublish, confirmWithPassword, open, openAsOwner, signIn } from './helpers'

// What the guide tells people to copy has to work, so this test copies it.

test('the owner connects an AI with what the guide says', async ({ browser, page, playwright }) => {
  const boss = await openAsOwner(browser)
  const { features } = (await (await boss.request.get('/api/configuration')).json()) as { features: { key: string; isEnabled: boolean }[] }
  if (!features.find((f) => f.key === 'ai-assistant')!.isEnabled) {
    await signIn(page)
    const draft = await page.request.post('/api/configuration/drafts', { data: { title: 'AI - turn on', changes: [{ section: 'features', key: 'ai-assistant', value: { enabled: true } }] } })
    await boss.goto(`/admin/#/configuration/drafts/${((await draft.json()) as { id: string }).id}`)
    await approveAndPublish(boss)
  }
  await open(boss, 'AI')
  await boss.getByRole('button', { name: /^Connect an AI/ }).click()
  await expect(boss.getByText('<key>', { exact: true }).first()).toBeVisible()
  await boss.getByLabel('Name', { exact: true }).fill('AI - Guide')
  await boss.getByRole('button', { name: 'Create key' }).click()
  await confirmWithPassword(boss, owner.password)
  const key = (await boss.getByTestId('new-key').textContent())!

  await boss.getByRole('button', { name: 'Cursor' }).click()
  const { anyshop } = (JSON.parse((await boss.locator('.copy-text code').textContent())!) as { mcpServers: { anyshop: { url: string; headers: Record<string, string> } } }).mcpServers
  expect(anyshop.headers.Authorization).toBe(`Bearer ${key}`)
  const ai = await playwright.request.newContext()
  const reply = await ai.post(anyshop.url, { headers: { ...anyshop.headers, Accept: 'application/json, text/event-stream' }, data: { jsonrpc: '2.0', id: 1, method: 'tools/list' } })
  expect(reply.status()).toBe(200)
  // The guide lists every tool that the AI gets, and no other.
  const real = [...(await reply.text()).matchAll(/"name":"([a-z_]+)","title"/g)].map((m) => m[1]!)
  expect(real.length).toBeGreaterThan(8)
  expect((await boss.locator('.tool-list summary code').allTextContents()).toSorted()).toEqual(real.toSorted())

  for (const [name, text] of [['Claude Code', `Bearer ${key}`], ['Codex', 'ANYSHOP_KEY'], ['Another AI', `Bearer ${key}`], ['VS Code', '${input:anyshop-key}']]) {
    await boss.getByRole('button', { name, exact: true }).click()
    await expect(boss.locator('.copy-text code')).toContainText(text!)
    await expect(boss.locator('.copy-text code')).toContainText('/api/mcp')
  }
  // This one keeps the key out of the file.
  await expect(boss.locator('.copy-text code')).not.toContainText(key)
})

test('the owner sees who can work, and people choose whom they ask', async ({ browser }) => {
  const boss = await openAsOwner(browser)
  await open(boss, 'AI')
  await boss.getByRole('button', { name: 'Add an AI: Design the web shop' }).click()
  await boss.getByRole('button', { name: 'In this shop' }).click()
  // A well-known provider needs no address and brings its models.
  await boss.getByLabel('Provider').selectOption({ label: 'Gemini (Google)' })
  await expect(boss.getByLabel('Address')).toHaveCount(0)
  await expect(boss.getByLabel('Model')).toContainText('Gemini 3.8 Flash')
  await boss.getByLabel('Provider').selectOption({ label: 'Another one that works like OpenAI' })
  await boss.getByLabel('Name', { exact: true }).fill('AI - Mai')
  await boss.getByLabel('Address').fill('https://127.0.0.1/v1')
  await boss.getByLabel('Key').fill('not-a-key')
  await boss.getByLabel('Name of the model').fill('some-model')
  await boss.getByRole('button', { name: 'Try it and save' }).click()
  await confirmWithPassword(boss, owner.password)
  // The address of a stranger never leads into the server.
  await expect(boss.locator('form .error').first()).toContainText('does not answer as expected')
  await boss.getByRole('button', { name: 'Back' }).click()
  await expect(boss.getByRole('region', { name: 'AI - Mai' })).toHaveCount(0)
  await open(boss, 'Design')
  await boss.getByRole('button', { name: 'Ask AI' }).click()
  await expect(boss.getByText('No AI works in this shop itself.')).toBeVisible()
})
