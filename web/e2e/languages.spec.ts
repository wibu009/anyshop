import { expect, test } from '@playwright/test'
import { say, sayExactly, sayLabels, setServerWords } from '../src/shared/i18n/say'
import { setWords } from '../src/shared/i18n/t'
import words from '../src/shared/i18n/vi.json' with { type: 'json' }
import serverWords from '../src/shared/i18n/vi.server.json' with { type: 'json' }

// What the server writes is translated, and what people typed never is. This needs no page.

test.beforeAll(() => {
  setWords(words)
  setServerWords(serverWords)
})
test.afterAll(() => {
  setWords({})
  setServerWords({})
})

test('a rule of the shop is said in one language, however long it is', () => {
  for (const [text, translation] of [
    ['Everywhere, with the code WELCOME10, for 1 order of one customer: 10% off everything.', 'Mọi nơi, với mã WELCOME10, cho 1 đơn của mỗi khách: giảm 10% cho mọi thứ.'],
    [
      'In the web shop, with the code TET-27, for 1000 orders, for 2 orders of one customer, on Mon, Tue, from 14:00 to 17:00, until Dec 31, 2026: if the goods cost at least 300,000 VND, the delivery is free.',
      'Trên web, với mã TET-27, cho 1000 đơn, cho 2 đơn của mỗi khách, vào T2, T3, từ 14:00 đến 17:00, đến Dec 31, 2026: nếu tổng giá hàng ít nhất 300,000 VND thì miễn phí giao hàng.',
    ],
    ['Everywhere: if the goods cost at least 300,000 VND and “Milk, fresh and cold” costs at least 100 VND together, 10% off everything.', 'Mọi nơi: nếu tổng giá hàng ít nhất 300,000 VND và “Milk, fresh and cold” có tổng giá ít nhất 100 VND thì giảm 10% cho mọi thứ.'],
    ['At the counter: if there are at least 3 pieces of “Cups, from 2 to 3”, 10% off everything.', 'Tại quầy: nếu có ít nhất 3 cái “Cups, from 2 to 3” thì giảm 10% cho mọi thứ.'],
  ] as const)
    expect(say(text)).toBe(translation)
})

test('names that people typed stay as they are', () => {
  for (const [text, translation] of [
    ['"The Coffee House blend" is sold out.', '"The Coffee House blend" đã hết hàng.'],
    ['"Salt and pepper" is sold out.', '"Salt and pepper" đã hết hàng.'],
    ['Only 2 of "Card, Black" are left.', '"Card, Black" chỉ còn 2.'],
    ['Changed the price of Paper from 10 to 12', 'Đã đổi giá của Paper từ 10 thành 12'],
    ['Closed the cash register Main, difference 0', 'Đã đóng két Main, chênh lệch 0'],
    ['Event "Sale from May to June"', 'Sự kiện “Sale from May to June”'],
  ] as const)
    expect(say(text)).toBe(translation)
  for (const text of ['The shop rent, from November to December', 'Rent to Mr An', 'Clothes that are made to be worn, washed and worn again.', 'The font is Nunito now.']) expect(say(text)).toBe(text)
  expect(sayExactly('Changed the font to Nunito')).toBe('Changed the font to Nunito')
  expect(sayLabels('Text; Title: Paper; Width: Narrow, for reading')).toBe('Chữ; Tiêu đề: Paper; Chiều rộng: Narrow, for reading')
})

test('texts inside of other texts are translated if they are texts of AnyShop', () => {
  for (const [text, translation] of [
    ['The price is required.', 'Giá là bắt buộc.'],
    ['The price is required. The name is required.', 'Giá là bắt buộc. Tên là bắt buộc.'],
    ['This draft is already published.', 'Bản nháp này đã được xuất bản.'],
    ['Setting "Days to return goods"', 'Cài đặt “Số ngày được trả hàng”'],
    ['Everywhere, on Mon, Tue, from 20:00 to 23:00: 10% off everything.', 'Mọi nơi, vào T2, T3, từ 20:00 đến 23:00: giảm 10% cho mọi thứ.'],
    ['Everywhere: if there are at least 3 pieces, show “The gift and more”.', 'Mọi nơi: nếu có ít nhất 3 cái thì hiện “The gift and more”.'],
  ] as const)
    expect(say(text)).toBe(translation)
})

test('a long text never stops the page', () => {
  const begin = performance.now()
  for (const text of ['a to '.repeat(4000), '"a" '.repeat(140), 'x, '.repeat(190), '“'.repeat(600), '“'.repeat(300) + '”'.repeat(300), '“”'.repeat(300)]) say(text)
  expect(performance.now() - begin).toBeLessThan(300)
})
