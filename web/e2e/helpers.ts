import { createHash } from 'node:crypto'
import { readFileSync } from 'node:fs'
import { expect, type Browser, type Page } from '@playwright/test'
import { carriers, owner } from '../playwright.config'

// The AI account does everything it is allowed to do. Its public credentials have one source: the server code.
const accounts = readFileSync(
  new URL('../../src/Modules/Identity/AnyShop.Modules.Identity.Application/Accounts/AiAgentAccounts.cs', import.meta.url),
  'utf8',
)
const constant = (name: string) => {
  const value = accounts.match(new RegExp(`const string ${name} = "([^"]+)"`))?.[1]
  if (!value) throw new Error(`AiAgentAccounts.${name} was not found.`)
  return value
}
export const agent = { email: constant('OwnerEmail'), password: constant('OwnerPassword') }
export const staffAgent = { email: constant('StaffEmail'), password: constant('StaffPassword') }
export const sandbox = constant('LocationName')

export async function signIn(page: Page, account = agent) {
  await page.goto('/admin/')
  await page.getByLabel('Email').fill(account.email)
  await page.getByLabel('Password').fill(account.password)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.locator('.who')).toContainText(account.email)
}

export async function openAsOwner(browser: Browser) {
  const page = await (await browser.newContext()).newPage()
  await signIn(page, owner)
  return page
}

/** A device with a fingerprint sensor that always says yes. */
export async function addDevice(page: Page) {
  const browser = await page.context().newCDPSession(page)
  await browser.send('WebAuthn.enable')
  const { authenticatorId } = await browser.send('WebAuthn.addVirtualAuthenticator', {
    options: {
      protocol: 'ctap2',
      transport: 'internal',
      hasResidentKey: true,
      hasUserVerification: true,
      isUserVerified: true,
      automaticPresenceSimulation: true,
    },
  })
  return { browser, authenticatorId }
}

/** Loads the fixed development authenticator of an AI account, so nobody's real device is needed. */
export async function addFixedDevice(page: Page, account: { email: string; password: string }) {
  const { browser, authenticatorId } = await addDevice(page)
  expect((await page.request.post('/api/auth/sign-in', { data: account })).ok()).toBe(true)
  const { id } = (await (await page.request.get('/api/auth/me')).json()) as { id: string }
  await page.request.post('/api/auth/sign-out')
  await browser.send('WebAuthn.addCredential', {
    authenticatorId,
    credential: {
      credentialId: createHash('sha256').update(account.email).digest('base64'),
      isResidentCredential: true,
      rpId: 'localhost',
      privateKey: constant('PasskeyPrivateKey'),
      userHandle: Buffer.from(id).toString('base64'),
      // The server wants a higher number every time, and this device starts again with every run.
      signCount: Math.floor(Date.now() / 1000),
    },
  })
}

/** Sensitive changes ask for the password again, unless that happened a moment ago. */
export async function confirmWithPassword(page: Page, password: string) {
  const dialog = page.getByRole('dialog', { name: 'Confirm that it is you' })
  await dialog.getByLabel('Your password').fill(password)
  await dialog.getByRole('button', { name: 'Confirm' }).click()
}

/** Like people do it: Ctrl+K and the name. Waits for the new page, so the next step cannot act on a field of the old one. */
export async function open(page: Page, name: string) {
  // The designer covers the menu.
  const studio = page.locator('.studio')
  if (await studio.isVisible()) await page.keyboard.press('Control+k')
  else await page.getByRole('button', { name: 'Go to a page' }).click()
  const dialog = page.getByRole('dialog', { name: 'Go to a page' })
  await dialog.getByLabel('Name of the page').fill(name)
  await dialog.getByRole('button', { name, exact: true }).click()
  await expect(dialog).toBeHidden()
  if (name === 'Design') return expect(studio).toBeVisible()
  await expect(page.locator('.page-tabs, .rail-links').getByRole('link', { name, exact: true }).and(page.locator('[aria-current]')).first()).toBeVisible()
}

/** The cell of the stock page with what a product has at the AI Sandbox. */
export async function stockOf(page: Page, product: string) {
  await open(page, 'Stock')
  // The columns of the locations come a moment later than the page.
  await expect(page.getByRole('columnheader', { name: sandbox, exact: true })).toBeVisible()
  const column = (await page.getByRole('columnheader').allInnerTexts()).indexOf(sandbox)
  return page.getByRole('row', { name: product }).getByRole('cell').nth(column)
}

export async function approveAndPublish(page: Page) {
  await page.getByRole('button', { name: 'Approve this revision' }).click()
  await page.getByRole('button', { name: 'Publish', exact: true }).click()
  await expect(page.getByText('Published as')).toBeVisible()
}

/** Cash needs an open shift, and a shift stays open between the tests. */
export async function openShift(page: Page) {
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  const locationId = locations.find((l) => l.name === sandbox)!.id
  const open = (await (await page.request.get('/api/cash-shifts?open=true')).json()) as { locationId: string }[]
  if (open.some((s) => s.locationId === locationId)) return
  const response = await page.request.post('/api/cash-shifts', {
    data: { id: crypto.randomUUID(), locationId, openingFloat: '500000' },
  })
  expect(response.status()).toBe(201)
}

/** Creates a product type the way the owner does: a form, a preview, an approval and publishing. */
export async function publishType(browser: Browser, type: string, countedBy?: 'None', more?: (page: Page) => Promise<void>) {
  const page = await openAsOwner(browser)
  await open(page, 'Product types')
  await page.getByLabel('Type name').fill(type)
  if (countedBy) await page.getByLabel('Stock is counted by').selectOption(countedBy)
  await more?.(page)
  await page.getByRole('button', { name: 'Add attribute' }).click()
  await page.getByLabel('Attribute name').fill('Author')
  await page.getByLabel('Required').check()
  await page.getByRole('button', { name: 'Save as draft' }).click()
  await expect(page.getByRole('heading', { name: `New: Product type "${type}"` })).toBeVisible()
  await expect(page.getByRole('group', { name: /Preview of the/ }).getByLabel('Author')).toBeVisible()
  await approveAndPublish(page)
  await page.context().close()
}

/** A person opens the shop: only they may publish and choose which stock it sells. Returns its name. */
export async function openWebShop(browser: Browser) {
  const page = await openAsOwner(browser)
  await open(page, 'Quick start')
  await page.getByRole('button', { name: 'Set up a book shop' }).click()
  await expect(page.getByRole('heading', { name: 'Decide' })).toBeVisible()
  if (await page.getByRole('button', { name: 'Approve this revision' }).isEnabled()) await approveAndPublish(page)

  await open(page, 'Shop settings')
  const shopName = `Shop ${Date.now().toString(36)}`
  await page.getByLabel(/^Shop name/).fill(shopName)
  await page.getByRole('button', { name: 'Save as draft' }).click()
  await approveAndPublish(page)

  await open(page, 'Web shop')
  await page.getByRole('button', { name: sandbox }).click()
  await expect(page.getByRole('button', { name: sandbox })).toHaveAttribute('aria-pressed', 'true')
  const start = page.getByRole('button', { name: 'Open the web shop' })
  if (await start.isVisible()) {
    await start.click()
    await approveAndPublish(page)
  }
  await page.context().close()
  return shopName
}

/** Waits for a message to this address with these words in it. The simulator takes them all, and nothing leaves the computer. */
export async function mailTo(page: Page, address: string, words: string) {
  let found: string | undefined
  await expect(async () => {
    const mails = (await (await page.request.get(`${carriers}/mails`)).json()) as { recipient: string; subject: string; body: string }[]
    const mail = mails.find((m) => m.recipient === address && `${m.subject}\n${m.body}`.includes(words))
    expect(mail).toBeDefined()
    found = `${mail!.subject}\n${mail!.body}`
  }).toPass({ timeout: 20_000 })
  return found!
}
