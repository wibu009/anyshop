import { expect, test } from '@playwright/test'
import { owner } from '../playwright.config'

// The milestone 18 acceptance check in docs/ROADMAP.md: the whole application in two languages, light and dark.

test('somebody with a Vietnamese browser works in Vietnamese, and changes the language and the brightness', async ({ browser }) => {
  const page = await (await browser.newContext({ locale: 'vi-VN', colorScheme: 'light' })).newPage()
  await page.goto('/admin/')
  await expect(page.locator('html')).toHaveAttribute('lang', 'vi')
  // What the server says is translated, too.
  await page.getByLabel('Email').fill(owner.email)
  await page.getByLabel('Mật khẩu').fill('this-is-wrong')
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click()
  await expect(page.getByRole('alert')).toContainText('Email hoặc mật khẩu sai')
  await page.getByLabel('Mật khẩu').fill(owner.password)
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click()

  await page.getByRole('link', { name: 'Thiết lập' }).click()
  await page.getByRole('link', { name: 'Cài đặt cửa hàng' }).click()
  await expect(page.getByRole('textbox', { name: /^Tên cửa hàng/ })).toBeVisible()
  await expect(page.getByText('Hiện trên mọi trang và ở đầu mỗi hóa đơn.')).toBeVisible()

  const brightness = () => page.evaluate(() => getComputedStyle(document.documentElement).colorScheme)
  expect(await brightness()).toBe('light')
  await page.locator('.top').getByRole('button', { name: 'Nền tối' }).first().click()
  expect(await brightness()).toBe('dark')

  await page.locator('.top').getByLabel('Ngôn ngữ').first().selectOption({ label: 'English' })
  await expect(page.getByRole('textbox', { name: /^Shop name/ })).toBeVisible()
  await expect(page.locator('html')).toHaveAttribute('lang', 'en')
  expect(await brightness()).toBe('dark')
})

test('a visitor of the web shop chooses the language and the brightness, and can still read everything', async ({ browser }) => {
  // The owner sees a shop that is not open yet, too.
  const context = await browser.newContext({ locale: 'en-US' })
  expect((await context.request.post('/api/auth/sign-in', { data: { email: owner.email, password: owner.password } })).ok()).toBe(true)
  const page = await context.newPage()
  await page.goto('/')
  const shop = page.locator('.shop')
  const before = await shop.evaluate((e) => getComputedStyle(e).backgroundColor)
  await page.getByRole('button', { name: /^(Dark|Light) colors$/ }).click()
  await expect.poll(() => shop.evaluate((e) => getComputedStyle(e).backgroundColor)).not.toBe(before)
  const after = await shop.evaluate((e) => getComputedStyle(e).backgroundColor)

  await page.getByLabel('Language').selectOption({ label: 'Tiếng Việt' })
  await expect(page.getByRole('link', { name: 'Đơn của tôi đâu?' })).toBeVisible()
  // Both choices are still there.
  await expect.poll(() => shop.evaluate((e) => getComputedStyle(e).backgroundColor)).toBe(after)
  await page.goto('/cart')
  await expect(page.getByText('Giỏ hàng của bạn đang trống')).toBeVisible()
})
