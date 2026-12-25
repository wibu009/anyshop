import { createHmac } from 'node:crypto'
import { expect, test, type Page } from '@playwright/test'
import { owner } from '../playwright.config'
import { confirmWithPassword, open, openAsOwner, sandbox } from './helpers'

// The milestone 30 acceptance check in docs/ROADMAP.md, as far as people see it.

/** Plays an authenticator app. */
function codeOf(key: string, later = 0) {
  const bits = [...key.replaceAll(' ', '')].map((c) => 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567'.indexOf(c).toString(2).padStart(5, '0')).join('')
  const counter = Buffer.alloc(8)
  counter.writeBigInt64BE(BigInt(Math.floor(Date.now() / 30_000) + later))
  const hash = createHmac('sha1', Buffer.from(bits.match(/.{8}/g)!.map((b) => parseInt(b, 2)))).update(counter).digest()
  return String((hash.readUInt32BE(hash.at(-1)! & 15) & 0x7fffffff) % 1_000_000).padStart(6, '0')
}

async function fillSignIn(page: Page, email: string, password: string) {
  await page.goto('/admin/')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill(password)
  await page.getByRole('button', { name: 'Sign in' }).click()
}

test('a role asks for a second step, and a lost phone is no problem', async ({ browser }) => {
  const id = Date.now().toString(36)
  const [role, name, email, password] = [`AI - Strict ${id}`, `AI - Minh ${id}`, `minh-${id}@example.test`, 'river lamp cousin seven']
  const page = await openAsOwner(browser)
  await open(page, 'Roles')
  await page.getByLabel('Name of the role').fill(role)
  await page.getByLabel('See all orders').check()
  await page.getByLabel('Needs a passkey or an authenticator app').check()
  await page.getByRole('button', { name: 'Create role' }).click()
  await confirmWithPassword(page, owner.password)
  await expect(page.getByRole('row', { name: role })).toContainText('Needed')
  await open(page, 'Staff')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Name', { exact: true }).fill(name)
  await page.getByLabel('First password').fill('password123')
  await page.getByLabel('Role').selectOption({ label: role })
  await page.getByLabel(sandbox).check()
  await page.getByRole('button', { name: 'Create account' }).click()
  await expect(page.getByText('Many people use this password').first()).toBeVisible()
  await page.getByLabel('First password').fill('first-password')
  await page.getByRole('button', { name: 'Create account' }).click()
  await expect(page.getByRole('row', { name })).toContainText('First password')

  const phone = await (await browser.newContext({ viewport: { width: 390, height: 800 } })).newPage()
  await fillSignIn(phone, email, 'first-password')
  await phone.getByLabel('New password').fill(password)
  await phone.getByRole('button', { name: 'Change password' }).click()
  await confirmWithPassword(phone, 'first-password')

  // The role opens nothing yet.
  await expect(phone.getByRole('heading', { name: `One more step, ${name}` })).toBeVisible()
  await expect(phone.getByRole('navigation')).toHaveCount(0)
  await phone.getByRole('button', { name: 'Set up an app' }).click()
  await expect(phone.getByAltText('Code to scan with the authenticator app')).toBeVisible()
  const key = await phone.locator('.setup-key').innerText()
  await phone.getByLabel('The 6 digits').fill('000000')
  await phone.getByRole('button', { name: 'Turn on' }).click()
  await expect(phone.getByText('This code is wrong').first()).toBeVisible()
  await phone.getByLabel('The 6 digits').fill(codeOf(key))
  await phone.getByRole('button', { name: 'Turn on' }).click()
  const items = phone.getByRole('list', { name: 'Recovery codes' }).getByRole('listitem')
  await expect(items).toHaveCount(10)
  // The page looks for news by itself, and the codes have to stay.
  const news = phone.waitForResponse('**/api/auth/me')
  await phone.evaluate(() => window.dispatchEvent(new Event('online')))
  await news
  await phone.waitForTimeout(300)
  await expect(items).toHaveCount(10)
  const codes = await items.allInnerTexts()
  expect(await phone.evaluate(() => document.documentElement.scrollWidth - innerWidth)).toBeLessThanOrEqual(0)
  await phone.getByRole('button', { name: 'I saved the codes' }).click()
  await expect(phone.getByRole('navigation', { name: 'Main' })).toBeVisible()

  // Another browser needs the password and a code.
  const computer = await (await browser.newContext()).newPage()
  await fillSignIn(computer, email, password)
  await expect(computer.getByLabel('Code from your authenticator app')).toBeFocused()
  await computer.getByLabel('Code from your authenticator app').fill('123456')
  await computer.getByRole('button', { name: 'Sign in' }).click()
  await expect(computer.getByText('This code is wrong').first()).toBeVisible()
  await computer.getByLabel('Code from your authenticator app').fill(codeOf(key, 1))
  await computer.getByRole('button', { name: 'Sign in' }).click()
  await expect(computer.locator('.who')).toContainText(email)

  // The phone is lost: end its session, and get in again with a recovery code.
  await open(computer, 'My account')
  const devices = computer.getByRole('row').filter({ hasText: 'Chrome on' })
  await expect(devices).toHaveCount(2)
  await computer.getByRole('button', { name: /^Sign out on Chrome/ }).click()
  await expect(devices).toHaveCount(1)
  await phone.goto('/admin/#/account')
  await phone.reload()
  await expect(phone.getByRole('heading', { name: 'Sign in to AnyShop' })).toBeVisible()
  await fillSignIn(phone, email, password)
  await phone.getByLabel('Code from your authenticator app').fill(codes[0]!)
  await phone.getByRole('button', { name: 'Sign in' }).click()
  await expect(phone.locator('.who')).toContainText(email)
  await open(phone, 'My account')
  await expect(phone.getByText('9 recovery codes are left')).toBeVisible()
})
