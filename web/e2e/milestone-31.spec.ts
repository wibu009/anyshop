import { expect, test, type Page } from '@playwright/test'
import { open, openShift, openWebShop, publishType, sandbox, signIn } from './helpers'

// The milestone 31 acceptance check in docs/ROADMAP.md, as far as it is built: a coffee needs no stock, and a tea has toppings.

async function createDrink(page: Page, type: string, name: string, sku: string) {
  await open(page, 'New product')
  await page.getByLabel('Product type').selectOption({ label: type })
  await page.getByLabel('Name', { exact: true }).fill(name)
  await page.getByLabel('SKU').fill(sku)
  await page.getByLabel('Selling price').fill('35000')
  await page.getByLabel('Author').fill('Mai')
  await page.getByRole('button', { name: 'Create product' }).click()
  await expect(page.getByText(`Created “${name}”`)).toBeVisible()
}

test('a coffee is sold without ever being received', async ({ page, browser }) => {
  const id = Date.now().toString(36)
  const [type, coffee] = [`AI - Drink ${id}`, `AI - Milk coffee ${id}`]
  await publishType(browser, type, 'None')
  await signIn(page)
  await openShift(page)
  await createDrink(page, type, coffee, `ai-c-${id}`)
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

test('a guest chooses a topping, at the counter, on the phone and in the web shop', async ({ page, browser }) => {
  test.slow()
  const id = Date.now().toString(36)
  const [type, tea] = [`AI - Tea ${id}`, `AI - Milk tea ${id}`]
  await openWebShop(browser)
  await publishType(browser, type, 'None', async (form) => {
    const extras = async (index: number, name: string, items: [string, string][]) => {
      await form.getByRole('button', { name: 'Add extras' }).click()
      const group = form.getByRole('group').filter({ has: form.getByLabel('What it is about') }).nth(index)
      await group.getByLabel('What it is about').fill(name)
      for (const [n, [item, price]] of items.entries()) {
        if (n > 0) await group.getByRole('button', { name: 'Add something to choose' }).click()
        await group.getByRole('textbox', { name: 'To choose' }).nth(n).fill(item)
        await group.getByLabel('Adds to the price').nth(n).fill(price)
      }
      return group
    }
    const sugar = await extras(0, 'Sugar', [['Less', '0'], ['Full', '0']])
    await sugar.getByLabel('The customer has to choose').check()
    const topping = await extras(1, 'Topping', [['Pearls', '5000'], ['Jelly', '7000']])
    await topping.getByLabel('At most').fill('2')
  })
  await signIn(page)
  await openShift(page)
  await createDrink(page, type, tea, `ai-t-${id}`)
  await expect(page.getByRole('link', { name: 'receive stock' })).toHaveCount(0)

  // At the counter: two teas that are not the same.
  await open(page, 'Sell')
  await page.getByLabel('Location').selectOption({ label: sandbox })
  await page.getByRole('searchbox', { name: 'Find a product to tap' }).fill(tea)
  const tile = page.getByRole('button', { name: tea }).first()
  await tile.click()
  await expect(page.getByText(`Choose "Sugar" for "${tea}".`)).toBeVisible()
  const lines = page.getByRole('list', { name: 'Cart' }).getByRole('listitem')
  await lines.nth(0).getByRole('radio', { name: 'Less' }).check()
  await lines.nth(0).getByRole('checkbox', { name: 'Pearls +5,000' }).check()
  await lines.nth(0).getByLabel(/^Note for/).fill('Not too cold')
  await tile.click()
  await expect(lines).toHaveCount(2)
  await expect(lines.nth(0).getByRole('button', { name: /^Change what was chosen for/ })).toHaveText('Sugar: Less, Topping: Pearls, “Not too cold”')
  await lines.nth(1).getByRole('radio', { name: 'Full' }).check()
  await expect(page.getByText('Total: 75,000 VND')).toBeVisible()
  // A scanner while a topping has the focus: the code arrives, and nobody pays by accident.
  await page.keyboard.type(`ai-t-${id}`)
  await page.keyboard.press('Enter')
  await expect(lines).toHaveCount(3)
  await lines.nth(2).getByRole('radio', { name: 'Full' }).check()
  await page.keyboard.press('Enter')
  // The same tea twice is fine.
  await expect(page.getByText('Total: 110,000 VND')).toBeVisible()
  await expect(page.getByText('in cash.')).toHaveCount(0)
  await lines.nth(2).getByRole('button', { name: `Remove ${tea}, 3` }).click()
  await expect(page.getByText('Total: 75,000 VND')).toBeVisible()
  // On a phone, the page stays at the products while somebody taps.
  await page.setViewportSize({ width: 390, height: 844 })
  await page.evaluate(() => window.scrollTo(0, 0))
  await tile.click()
  await expect(lines).toHaveCount(3)
  expect(await page.evaluate(() => window.scrollY)).toBeLessThan(200)
  await lines.nth(2).getByRole('button', { name: `Remove ${tea}, 3` }).click()
  await page.setViewportSize({ width: 1280, height: 720 })
  await expect(page.getByText('Total: 75,000 VND')).toBeVisible()
  await page.getByRole('button', { name: 'Take cash and complete sale' }).click()
  await expect(page.getByText('75,000 VND in cash.')).toBeVisible()
  await page.getByRole('status').getByRole('link', { name: /^C-/ }).click()
  await expect(page.getByRole('cell', { name: /Sugar: Less, Topping: Pearls.*Not too cold/s })).toBeVisible()

  // Somebody calls and orders one.
  await open(page, 'Write down an order')
  await page.getByRole('searchbox', { name: 'Find a product to tap' }).fill(tea)
  await page.getByRole('button', { name: tea }).first().click()
  const phoned = page.getByRole('list', { name: 'Products of the order' })
  await phoned.getByRole('radio', { name: 'Less' }).check()
  await phoned.getByRole('checkbox', { name: 'Jelly +7,000' }).check()
  await expect(phoned.locator('.cart-amount')).toHaveText(/42,000/)

  // In the web shop.
  await open(page, 'Stock')
  await page.getByRole('link', { name: tea }).click()
  await page.getByLabel('Show it in the web shop').check()
  await page.getByRole('button', { name: 'Save product' }).click()
  await expect(page.getByText('Saved.')).toBeVisible()
  const visitor = await (await browser.newContext({ viewport: { width: 390, height: 844 } })).newPage()
  await visitor.goto((await page.getByRole('link', { name: 'Look at it' }).getAttribute('href'))!)
  await expect(visitor.getByRole('button', { name: 'Choose sugar' })).toBeDisabled()
  await visitor.getByRole('radio', { name: 'Less' }).check()
  await visitor.getByRole('button', { name: 'Add to cart' }).click()
  await visitor.getByRole('checkbox', { name: 'Pearls +5,000' }).check()
  await expect(visitor.locator('.big-price')).toContainText('40,000')
  await visitor.getByLabel('Note', { exact: true }).fill('Extra straw')
  await visitor.getByRole('button', { name: 'Add to cart' }).click()
  await visitor.getByRole('link', { name: 'Go to the cart' }).click()
  await expect(visitor.locator('.cart-line')).toHaveCount(2)
  await expect(visitor.locator('.cart-line').nth(1)).toContainText('Sugar: Less, Topping: Pearls')
  await expect(visitor.locator('.cart-line').nth(1)).toContainText('Extra straw')
  await expect(visitor.locator('.totals .sum')).toContainText('75,000')
  await visitor.locator('.cart-line').nth(0).getByRole('button', { name: `Remove ${tea}` }).click()
  await expect(visitor.locator('.totals .sum')).toContainText('40,000')
  await visitor.getByRole('link', { name: 'Order now' }).click()
  await visitor.getByLabel('Name', { exact: true }).fill('Lan')
  await visitor.getByLabel('Phone number').fill(`09${String(Date.now()).slice(-8)}`)
  await visitor.getByLabel('Address').fill('1 Test Street')
  await visitor.getByRole('button', { name: /^Order/ }).click()
  await expect(visitor.getByText('Extra straw')).toBeVisible()
  await visitor.context().close()
})
