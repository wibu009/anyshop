import { readFileSync } from 'node:fs'
import { expect, type Browser, type Page } from '@playwright/test'
import { owner } from '../playwright.config'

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
export const sandbox = constant('LocationName')

export async function signIn(page: Page, account = agent) {
  await page.goto('/')
  await page.getByLabel('Email').fill(account.email)
  await page.getByLabel('Password').fill(account.password)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByText(account.email)).toBeVisible()
}

export async function openAsOwner(browser: Browser) {
  const page = await (await browser.newContext()).newPage()
  await signIn(page, owner)
  return page
}

/** Waits for the new page, so the next step cannot act on a field of the old one. */
export async function open(page: Page, name: string) {
  const link = page.getByRole('link', { name, exact: true })
  await link.click()
  await expect(link).toHaveAttribute('aria-current', 'page')
}

export async function approveAndPublish(page: Page) {
  await page.getByRole('button', { name: 'Approve this revision' }).click()
  await page.getByRole('button', { name: 'Publish', exact: true }).click()
  await expect(page.getByText('Published as')).toBeVisible()
}

/** Creates a product type the way the owner does: a form, a preview, an approval and publishing. */
export async function publishType(browser: Browser, type: string) {
  const page = await openAsOwner(browser)
  await open(page, 'Product types')
  await page.getByLabel('Type name').fill(type)
  await page.getByRole('button', { name: 'Add attribute' }).click()
  await page.getByLabel('Attribute name').fill('Author')
  await page.getByLabel('Required').check()
  await page.getByRole('button', { name: 'Save as draft' }).click()
  await expect(page.getByRole('heading', { name: `New: Product type "${type}"` })).toBeVisible()
  await expect(page.getByRole('group', { name: /Preview of the/ }).getByLabel('Author')).toBeVisible()
  await approveAndPublish(page)
  await page.context().close()
}
