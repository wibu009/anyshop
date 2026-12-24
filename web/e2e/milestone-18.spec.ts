import { expect, test } from '@playwright/test'
import { openShift, sandbox, signIn } from './helpers'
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

test('money whose answer got lost is not recorded twice when somebody changes the language', async ({ page }) => {
  await signIn(page)
  await openShift(page)
  const shifts = async () => (await (await page.request.get('/api/cash-shifts?open=true')).json()) as { id: string; locationId: string }[]
  const locations = (await (await page.request.get('/api/locations')).json()) as { id: string; name: string }[]
  const shift = (await shifts()).find((s) => s.locationId === locations.find((l) => l.name === sandbox)!.id)!
  const reason = `AI - Change ${Date.now().toString(36)}`
  await page.goto(`/admin/#/cash/${shift.id}`)
  await page.getByLabel('Amount').fill('1000')
  await page.getByLabel('Reason').fill(reason)
  // The server saves it, but the answer never arrives.
  await page.route('**/api/cash-movements', async (route) => {
    await route.fetch()
    await route.abort()
  })
  await page.getByRole('button', { name: 'Save movement' }).click()
  await expect(page.getByRole('button', { name: 'Send again' })).toBeVisible()
  await page.unroute('**/api/cash-movements')

  await page.locator('.top').getByLabel('Language').first().selectOption({ label: 'Tiếng Việt' })
  await expect(page.getByText('Máy chủ chưa xác nhận lần thêm hoặc rút tiền vừa rồi')).toBeVisible()
  await page.getByRole('button', { name: 'Gửi lại' }).click()
  await expect(page.getByRole('button', { name: 'Gửi lại' })).toHaveCount(0)
  const { movements } = (await (await page.request.get(`/api/cash-shifts/${shift.id}`)).json()) as { movements: { reason: string }[] }
  expect(movements.filter((m) => m.reason === reason)).toHaveLength(1)
})
