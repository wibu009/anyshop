import { expect, test } from '@playwright/test'
import { owner } from '../playwright.config'
import { confirmWithPassword, open, openAsOwner, openShift, signIn, staffAgent } from './helpers'

// The second half of the milestone 30 acceptance check in docs/ROADMAP.md.

test('the owner stops everything while a cashier goes on selling, looks around, and starts again', async ({ browser }) => {
  const page = await openAsOwner(browser)
  await openShift(page)
  const till = await (await browser.newContext()).newPage()
  await signIn(till, staffAgent)
  page.on('dialog', (d) => void d.accept())

  await open(page, 'Security')
  await expect(page.getByRole('button', { name: 'Start everything again' })).toHaveCount(0)
  await page.getByRole('button', { name: 'Stop everything now' }).click()
  await expect(page.getByRole('heading', { name: /^The shop is stopped since/ })).toBeVisible()
  try {
    // The cashier is out, signs in again and can sell.
    await till.reload()
    await signIn(till, staffAgent)
    await expect(till.getByText('Selling goes on.')).toBeVisible()
    await open(till, 'Sell')
    await expect(till.locator('main[data-page="sell"]').getByRole('combobox').first()).toBeEnabled()

    // The owner cannot change a price now, and sees what each account did.
    await open(page, 'Roles')
    await expect(page.getByText('The owner has stopped refunds')).toBeVisible()
    await page.getByRole('link', { name: 'What to do now' }).click()
    await page.getByRole('link', { name: 'What your own account did' }).click()
    await expect(page.getByRole('heading', { name: 'What Owner did' })).toBeVisible()
    await expect(page.getByRole('row', { name: /^Sales/ })).toBeVisible()
    await expect(page.getByRole('row', { name: /Signed in now/ }).first()).toBeVisible()
    await expect(page.getByText('Stopped refunds, prices and settings').first()).toBeVisible()
    await page.getByRole('button', { name: 'Last 24 hours' }).click()
    await expect(page.getByRole('button', { name: 'Last 24 hours' })).toHaveAttribute('aria-pressed', 'true')
  } finally {
    // The other checks share this shop.
    await open(page, 'Security')
    await page.getByRole('button', { name: 'Start everything again' }).click()
    await confirmWithPassword(page, owner.password)
    await expect(page.getByRole('button', { name: 'Stop everything now' })).toBeVisible()
  }
})
