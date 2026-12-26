import { expect, test } from '@playwright/test'
import { owner } from '../playwright.config'
import { addDevice, addFixedDevice, open, openAsOwner, openShift, sandbox, signIn, staffAgent, mailTo } from './helpers'

// The milestone 4 acceptance check in docs/ROADMAP.md, as far as people see it. The attacks themselves are in the
// server tests, in the folder Identity.

test('the owner creates a cashier, who gets in with a passkey and sees only their own work', async ({ browser }) => {
  const id = Date.now().toString(36)
  const [role, name, email] = [`AI - Till ${id}`, `AI - Lan ${id}`, `lan-${id}@example.test`]
  const page = await openAsOwner(browser)
  await openShift(page)
  await open(page, 'Roles')
  await page.getByLabel('Name of the role').fill(role)
  for (const permission of ['Sell at the counter', 'See all orders']) await page.getByLabel(permission).check()
  await page.getByLabel('Largest discount').fill('10')
  await page.getByRole('button', { name: 'Create role' }).click()

  // An open session is not enough: the dialog asks for the password, because this owner has no passkey.
  const dialog = page.getByRole('dialog', { name: 'Confirm that it is you' })
  await dialog.getByLabel('Your password').fill('not the password')
  await dialog.getByRole('button', { name: 'Confirm' }).click()
  await expect(dialog.getByRole('alert')).toContainText('wrong')
  // The keyboard stays in the dialog, and Escape closes it without saving anything.
  for (let i = 0; i < 6; i++) await page.keyboard.press('Tab')
  expect(await page.evaluate(() => document.activeElement === document.body || !!document.activeElement?.closest('dialog'))).toBe(true)
  await page.keyboard.press('Escape')
  await expect(dialog).toHaveCount(0)
  await expect(page.getByRole('row', { name: role })).toHaveCount(0)
  await page.getByRole('button', { name: 'Create role' }).click()
  await dialog.getByLabel('Your password').fill(owner.password)
  await dialog.getByRole('button', { name: 'Confirm' }).click()
  await expect(page.getByRole('row', { name: role })).toContainText('10%')

  await open(page, 'Staff')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Name', { exact: true }).fill(name)
  await page.getByLabel('First password').fill('first-password')
  await page.getByLabel('Role').selectOption({ label: role })
  await page.getByLabel(sandbox).check()
  await page.getByRole('button', { name: 'Create account' }).click()
  await expect(page.getByRole('row', { name })).toContainText('First password')

  // The cashier replaces the password from the owner, and then adds a passkey.
  const till = await (await browser.newContext()).newPage()
  await addDevice(till)
  await till.goto('/admin/')
  await till.getByLabel('Email').fill(email)
  await till.getByLabel('Password').fill('first-password')
  await till.getByRole('button', { name: 'Sign in' }).click()
  await expect(till.getByRole('heading', { name: `Welcome, ${name}` })).toBeVisible()
  await expect(till.getByRole('navigation')).toHaveCount(0)
  await till.getByLabel('New password').fill('my-own-password')
  await till.getByRole('button', { name: 'Change password' }).click()
  await till.getByLabel('Your password').fill('first-password')
  await till.getByRole('button', { name: 'Confirm' }).click()
  await expect(till.getByRole('navigation', { name: 'Main' }).getByRole('link')).toHaveText(['Home', 'Counter', 'Goods', 'People'])
  await till.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Counter' }).click()
  // Other checks may have turned repairs on, and whoever sells can look up a warranty.
  await expect(till.getByRole('navigation', { name: 'Counter' }).getByRole('link').filter({ hasNotText: 'Repairs' })).toHaveText(['Sell', 'Orders', 'Till without a connection'])

  await open(till, 'My account')
  await till.getByLabel('Name of the device').fill('Till tablet')
  await till.getByRole('button', { name: 'Add a passkey' }).click()
  await expect(till.getByText('Till tablet', { exact: true })).toBeVisible()
  await till.locator('summary[aria-label="Your account"]').click()
  await till.getByRole('button', { name: 'Sign out', exact: true }).click()

  // The password alone no longer opens the account.
  await till.getByLabel('Email').fill(email)
  await till.getByLabel('Password').fill('my-own-password')
  await till.getByRole('button', { name: 'Sign in', exact: true }).click()
  await expect(till.getByRole('alert')).toContainText('Sign in with the passkey')
  await till.getByRole('button', { name: 'Use a passkey' }).click()
  await expect(till.locator('.who')).toContainText(email)

  // Only their own location, and no costs.
  await open(till, 'Sell')
  await expect(till.getByLabel('Location').getByRole('option')).toHaveText(['Choose…', sandbox])
  await open(till, 'Stock')
  await expect(till.getByRole('button', { name: /Change price/ })).toHaveCount(0)

  // Without the permission, nobody is sent to a page that refuses them.
  await expect(till.getByRole('link', { name: 'Open one' })).toHaveCount(0)

  // The owner gives the role more to do. The till shows it with the next page, without signing in again.
  await open(page, 'Roles')
  await page.getByRole('button', { name: `Edit ${role}` }).click()
  await page.getByLabel('See the stock ledger').check()
  await page.getByRole('button', { name: 'Save role' }).click()
  await expect(page.getByRole('row', { name: role })).toContainText('ledger')
  // The new page shows up with the next click, and so does its tab.
  await open(till, 'Orders')
  await open(till, 'Stock ledger')
  await open(page, 'Staff')

  // The owner closes the account, and the open session ends with the next click.
  await page.getByRole('button', { name: `Close the account of ${name}` }).click()
  await expect(page.getByRole('row', { name })).toContainText('Closed')
  await till.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Goods' }).click()
  await expect(till.getByRole('heading', { name: 'Sign in to AnyShop' })).toBeVisible()
})

test('a new passkey for the owner waits, and stopping it signs everyone out', async ({ browser }) => {
  const page = await openAsOwner(browser)
  await openShift(page)
  await addDevice(page)
  // Left over if an earlier run stopped halfway.
  const { changes } = (await (await page.request.get('/api/security')).json()) as { changes: { id: string; status: string }[] }
  for (const change of changes.filter((c) => c.status === 'Waiting')) {
    await page.request.post(`/api/security/changes/${change.id}/cancel`)
    await page.request.post('/api/auth/sign-in', { data: owner })
  }
  await expect(page.getByText('Your account has only a password')).toBeVisible()
  await open(page, 'My account')
  await page.getByLabel('Name of the device').fill('Unknown phone')
  await page.getByRole('button', { name: 'Add a passkey' }).click()
  await page.getByLabel('Your password').fill(owner.password)
  await page.getByRole('button', { name: 'Confirm' }).click()
  // The shop of these checks has sales already, so it is open for business.
  await expect(page.getByText('This change waits until')).toBeVisible()

  await open(page, 'Security')
  // The message about it has the link that stops it, for an owner who cannot sign in any more.
  expect(await mailTo(page, owner.email, 'Unknown phone')).toContain('/#/cancel-change/')
  await expect(page.getByRole('button', { name: 'Change limit' })).toBeDisabled()
  await expect(page.getByText('Add the passkey "Unknown phone"').first()).toBeVisible()
  page.on('dialog', (question) => void question.accept())
  await page.getByRole('button', { name: 'Cancel this change' }).click()
  await expect(page.getByRole('heading', { name: 'Sign in to AnyShop' })).toBeVisible()
})

test('the link from a message opens without signing in and explains itself', async ({ page }) => {
  await page.goto('/admin/#/cancel-change/not-a-real-token')
  await page.getByRole('button', { name: 'Cancel the change' }).click()
  await expect(page.getByRole('alert')).toContainText('the link is not valid')
})

test('an AI agent signs in as staff with its fixed development authenticator', async ({ page }) => {
  await addFixedDevice(page, staffAgent)
  await page.goto('/admin/')
  await page.getByRole('button', { name: 'Use a passkey' }).click()
  await expect(page.locator('.who')).toContainText(staffAgent.email)
  await open(page, 'My account')
  await expect(page.getByRole('navigation', { name: 'People' }).getByRole('link')).toHaveText(['My account'])
})

test('an AI with the access of an owner does not manage people or security', async ({ page }) => {
  await signIn(page)
  await open(page, 'My account')
  await expect(page.getByRole('navigation', { name: 'People' }).getByRole('link')).toHaveText(['Audit log', 'My account'])
  expect((await page.request.get('/api/staff')).status()).toBe(403)
})
