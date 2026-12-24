import { expect, test, type Page } from '@playwright/test'
import { owner } from '../playwright.config'
import { approveAndPublish, confirmWithPassword, open, openAsOwner, signIn } from './helpers'

// The milestone 2 acceptance check in docs/ROADMAP.md: an AI assistant drafts through MCP, the owner decides in the browser.

/** Calls a tool the way an MCP client does, with nothing but the key. */
async function callTool(page: Page, key: string, name: string, args: object) {
  const response = await page.context().browser()!.newContext().then((c) =>
    c.request.post(`${new URL(page.url()).origin}/api/mcp`, {
      headers: { Authorization: `Bearer ${key}`, Accept: 'application/json, text/event-stream' },
      data: { jsonrpc: '2.0', id: 1, method: 'tools/call', params: { name, arguments: args } },
    }),
  )
  expect(response.status()).toBe(200)
  const message = JSON.parse((await response.text()).match(/^data: (.*)$/m)![1]!)
  return { failed: Boolean(message.error ?? message.result.isError), text: message.result?.content[0].text as string }
}

test('an AI drafts a product type, the owner publishes it and rolls it back', async ({ browser }) => {
  const id = Date.now().toString(36)
  const [type, key] = [`Comic ${id}`, `comic-${id}`]
  const page = await openAsOwner(browser)

  // The owner turns the feature on, through the same draft path, and connects an assistant.
  await open(page, 'Configuration')
  await expect(page.getByRole('button', { name: /Turn (on|off) AI assistant/ })).toBeVisible()
  const turnOn = page.getByRole('button', { name: 'Turn on AI assistant' })
  if (await turnOn.isVisible()) {
    await turnOn.click()
    await approveAndPublish(page)
  }
  await open(page, 'AI')
  await page.getByRole('button', { name: /^Connect an AI/ }).click()
  await page.getByLabel('Name', { exact: true }).fill(`Helper ${id}`)
  await page.getByRole('button', { name: 'Create key' }).click()
  await confirmWithPassword(page, owner.password)
  const secret = await page.getByTestId('new-key').innerText()

  // The assistant prepares a draft and gives the owner a link.
  const changes = (cover: string[]) => [
    {
      section: 'productTypes',
      key,
      value: { name: type, attributes: [{ key: 'cover', name: 'Cover', kind: 'Choice', required: true, choices: cover }] },
    },
  ]
  const created = await callTool(page, secret, 'create_draft', { title: `Sell ${type}`, changes: changes(['Hard', 'Soft']) })
  const draft = JSON.parse(created.text) as { id: string; ownerLink: string }
  expect((await callTool(page, secret, 'publish_draft', { id: draft.id })).failed).toBe(true)

  // The owner previews the generated form and approves.
  await page.goto(draft.ownerLink)
  await expect(page.getByText(`Helper ${id} (AI agent) for`).first()).toBeVisible()
  await expect(page.getByRole('group', { name: /Preview of the/ }).getByRole('combobox', { name: 'Cover' })).toContainText('Hard')
  await page.getByRole('button', { name: 'Approve this revision' }).click()
  await expect(page.getByRole('button', { name: 'Publish', exact: true })).toBeVisible()

  // The assistant edits the approved draft. The owner's screen still shows the old content, and publishing it fails.
  const edited = await callTool(page, secret, 'update_draft', { id: draft.id, revision: 1, title: `Sell ${type}`, changes: changes(['Paper']) })
  expect(edited.failed).toBe(false)
  await page.getByRole('button', { name: 'Publish', exact: true }).click()
  await expect(page.getByRole('alert')).toContainText('The draft was edited after you opened it')

  await page.getByRole('button', { name: 'Reload the draft' }).click()
  await expect(page.getByRole('group', { name: /Preview of the/ }).getByRole('combobox', { name: 'Cover' })).toContainText('Paper')
  await expect(page.getByRole('button', { name: 'Publish', exact: true })).toHaveCount(0)
  await approveAndPublish(page)

  await open(page, 'New product')
  await page.getByLabel('Product type').selectOption({ label: type })
  await expect(page.getByLabel('Cover')).toBeVisible()

  // Rolling back publishes the version before it again.
  await open(page, 'Configuration')
  await page.getByRole('link', { name: `Sell ${type}` }).click()
  const version = Number((await page.getByRole('link', { name: /^version \d+$/ }).innerText()).split(' ')[1])
  await page.goto(`/admin/#/configuration/versions/${version - 1}`)
  await expect(page.getByRole('heading', { name: `Removed: Product type "${type}"` })).toBeVisible()
  await page.getByRole('button', { name: `Roll back to version ${version - 1}` }).click()
  await expect(page.getByText(`Rolled back to version ${version - 1}.`)).toBeVisible()

  await open(page, 'New product')
  await expect(page.getByLabel('Product type')).toBeVisible()
  await expect(page.getByLabel('Product type')).not.toContainText(type)
  await open(page, 'Audit log')
  await expect(page.getByRole('row', { name: `Created the draft "Sell ${type}"` })).toContainText('AI agent')
  await expect(page.getByRole('row', { name: /Rolled back to version/ }).first()).toContainText('person')

  // A disconnected assistant is locked out at once.
  await open(page, 'AI')
  await page.getByRole('button', { name: `Disconnect Helper ${id}` }).click()
  await page.getByText(/^No longer here/).click()
  await expect(page.getByRole('region', { name: `Helper ${id}` })).toContainText('Disconnected')
})

test('an AI account can prepare a draft but not approve it', async ({ page }) => {
  await signIn(page)
  await open(page, 'Product types')
  await page.getByLabel('Type name').fill(`AI - Zine ${Date.now().toString(36)}`)
  await page.getByRole('button', { name: 'Save as draft' }).click()
  await page.getByRole('button', { name: 'Approve this revision' }).click()
  await expect(page.getByRole('alert')).toContainText('Only a person can approve')
  await page.getByRole('button', { name: 'Discard draft' }).click()
  await expect(page.getByText('Discarded')).toBeVisible()
})

test('a draft with any mistake can still be reviewed and discarded', async ({ browser }) => {
  const page = await openAsOwner(browser)
  const id = Date.now().toString(36)
  const broken: [string, unknown][] = [
    ['no-kind', { name: 'A', attributes: [{ key: 'a', name: 'A' }] }],
    ['null-attribute', { name: 'A', attributes: [null] }],
    ['null-attributes', { name: 'A', attributes: null }],
    ['text-choices', { name: 'A', attributes: [{ key: 'a', name: 'A', kind: 'Choice', choices: 'abc' }] }],
    ['wrong-case', { name: 'A', attributes: [{ key: 'a', name: 'A', Kind: 'Number', Required: true }] }],
    ['nonsense', { attributes: { name: 5 }, name: ['x'] }],
  ]
  const response = await page.request.post('/api/configuration/drafts', {
    data: { title: `Broken ${id}`, changes: broken.map(([key, value]) => ({ section: 'productTypes', key: `${key}-${id}`, value })) },
  })
  await page.goto(`/admin/#/configuration/drafts/${((await response.json()) as { id: string }).id}`)

  await expect(page.getByRole('alert')).toContainText('Fix this first')
  for (const [key] of broken) {
    await expect(page.getByRole('heading', { name: `New: Product type "${key}-${id}"` })).toBeVisible()
    await page.getByRole('button', { name: `Edit ${key}-${id}` }).click()
    await expect(page.getByRole('button', { name: 'Save draft' })).toBeVisible()
  }
  await expect(page.getByRole('button', { name: 'Approve this revision' })).toBeDisabled()
  await page.getByRole('button', { name: 'Discard draft' }).click()
  await expect(page.getByText('Discarded')).toBeVisible()
})
