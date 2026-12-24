import { expect, test } from '@playwright/test'
import { open, openAsOwner } from './helpers'

// The milestone 16 acceptance check in docs/ROADMAP.md: the books of the shop, ready for the accountant.

test('the owner writes down an expense and gives the books to the accountant', async ({ browser }) => {
  const id = Date.now().toString(36)
  const boss = await openAsOwner(browser)
  await open(boss, 'Expenses')
  await boss.getByLabel('What for').selectOption('Rent')
  await boss.getByLabel('Description').fill(`AI - Rent ${id}`)
  await boss.getByLabel('Amount, with tax').fill('110000')
  await boss.getByLabel('Tax rate in % (optional)').fill('10')
  await boss.getByRole('button', { name: 'Write it down' }).click()
  await expect(boss.getByRole('row', { name: `AI - Rent ${id}` })).toContainText('10,000')

  await open(boss, 'Books')
  await expect(boss.getByRole('note')).toContainText('only a suggestion')
  await boss.getByRole('button', { name: 'Expenses', exact: true }).click()
  await expect(boss.getByRole('row', { name: `AI - Rent ${id}` })).toContainText('100,000')
  await boss.getByLabel('Form').selectOption({ label: 'Việt Nam: hộ kinh doanh nộp thuế theo thu nhập (S2b đến S2e-HKD)' })
  await expect(boss.getByRole('note')).toContainText('chưa được xác minh')
  await boss.getByRole('button', { name: 'S2c-HKD Chi phí' }).click()
  await expect(boss.getByRole('row', { name: `AI - Rent ${id}` })).toContainText('110,000')
  const [file] = await Promise.all([boss.waitForEvent('download'), boss.getByRole('button', { name: 'Download for Excel' }).click()])
  expect(file.suggestedFilename()).toMatch(/^vn-household-income .*\.xlsx$/)

  // A form of one's own, without code.
  await boss.getByRole('button', { name: 'Change the form' }).click()
  await boss.getByLabel('Name', { exact: true }).fill(`AI - Own form ${id}`)
  await boss.getByLabel('Percentage of figure 7').fill('17')
  await boss.getByRole('button', { name: 'Save as draft' }).click()
  await expect(boss.getByText('Let your accountant check it.')).toBeVisible()
  await expect(boss.getByText('17% of')).toBeVisible()
  await boss.getByRole('button', { name: 'Discard draft' }).click()

  // A mistake is taken back by another entry.
  await open(boss, 'Expenses')
  await boss.getByRole('button', { name: `Reverse AI - Rent ${id}` }).click()
  await boss.getByLabel('What was wrong?').fill('Only a test')
  await boss.getByRole('button', { name: 'Reverse it' }).click()
  await expect(boss.getByRole('row', { name: 'Only a test' })).toContainText('-110,000')
})
