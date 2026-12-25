import { expect, test } from '@playwright/test'
import { open, openShift, publishType, sandbox, signIn } from './helpers'

// The milestone 31 acceptance check in docs/ROADMAP.md, as far as it is built: a coffee needs no stock.

test('a coffee is sold without ever being received', async ({ page, browser }) => {
  const id = Date.now().toString(36)
  const [type, coffee] = [`AI - Drink ${id}`, `AI - Milk coffee ${id}`]
  await publishType(browser, type, 'None')
  await signIn(page)
  await openShift(page)
  await open(page, 'New product')
  await page.getByLabel('Product type').selectOption({ label: type })
  await page.getByLabel('Name', { exact: true }).fill(coffee)
  await page.getByLabel('SKU').fill(`ai-c-${id}`)
  await page.getByLabel('Selling price').fill('35000')
  await page.getByLabel('Author').fill('Mai')
  await page.getByRole('button', { name: 'Create product' }).click()
  await expect(page.getByText(`Created “${coffee}”`)).toBeVisible()
  await open(page, 'Stock')
  await expect(page.getByRole('row', { name: coffee })).toContainText('Made to order')

  // Nobody can receive it, and everybody can buy it.
  await open(page, 'Receive goods')
  await expect(page.getByRole('combobox', { name: 'Product' }).getByRole('option', { name: coffee })).toHaveCount(0)
  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByLabel('Add a product').selectOption({ label: `${coffee} (AI-C-${id.toUpperCase()})` })
  await expect(page.getByText('Total: 35,000 VND')).toBeVisible()
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText('35,000 VND in cash.')).toBeVisible()
  // It can be sold again and again.
  await open(page, 'Stock')
  await expect(page.getByRole('row', { name: coffee })).toContainText('Made to order')
})
