import { language } from '../i18n/language'
/** How this shop writes amounts. Comes from its published settings. */
export interface Shop {
  name: string
  currency: string
  currencyDecimals: number
  numberFormat: string
  currencyDisplay: string
  /** Only for people who work here. Visitors of the web shop see their own time. */
  timeZone?: string
  /** Missing in what a till saved before there was such a list. */
  usesMakingList?: boolean
  /** Guests order with a code on their table. */
  usesTableCodes?: boolean
  sellsGiftCards?: boolean
  /** Also after the shop stopped selling them, as long as somebody has money on one. */
  takesGiftCards?: boolean
  takesRepairs?: boolean
  /** Also after the shop stopped taking them, as long as it still has something of a customer. */
  hasRepairs?: boolean
  usesAccounts?: boolean
  usesReviews?: boolean
}

let shop: Shop = { name: '', currency: '', currencyDecimals: 2, numberFormat: '1,234.56', currencyDisplay: 'Code' }

/** The separators for thousands and for decimals. */
const separators: Record<string, [string, string]> = {
  '1,234.56': [',', '.'],
  '1.234,56': ['.', ','],
  '1 234,56': ['\u00a0', ','],
}

export const setShopFormat = (next: Shop) => void (shop = next)
export const usesMakingList = () => shop.usesMakingList === true
export const usesTableCodes = () => shop.usesTableCodes === true
export const sellsGiftCards = () => shop.sellsGiftCards === true
export const takesGiftCards = () => shop.takesGiftCards === true
export const takesRepairs = () => shop.takesRepairs === true
export const hasRepairs = () => shop.hasRepairs === true
/** Customers can sign in to the web shop. */
export const hasAccounts = () => shop.usesAccounts === true
export const usesReviews = () => shop.usesReviews === true
export const shopName = () => shop.name || 'AnyShop'
/** Undefined for the time zone of this device. */
export const shopTimeZone = () => shop.timeZone
export const shopCurrency = () => shop.currency
export const currencyDecimals = () => shop.currencyDecimals
/** Between thousands, and before the decimals. */
export const shopSigns = () => separators[shop.numberFormat] ?? [',', '.']

/** Formats a decimal string without turning it into a floating point number. */
export function formatNumber(value: string, maximumFractionDigits = 2, minimumFractionDigits = 0) {
  const [thousands, decimal] = shopSigns()
  return new Intl.NumberFormat('en', { maximumFractionDigits, minimumFractionDigits })
    .formatToParts(value as Intl.StringNumericLiteral)
    .map((part) => (part.type === 'group' ? thousands : part.type === 'decimal' ? decimal : part.value))
    .join('')
}

/** Shows the smallest units of the currency, so 12.5 USD reads 12.50. An average cost can have more digits. */
export function formatMoney(value: string, currency?: string) {
  const amount = formatNumber(value, Math.max(2, shop.currencyDecimals), shop.currencyDecimals)
  if (!currency) return amount
  if (shop.currencyDisplay !== 'Symbol') return `${amount} ${currency}`

  const symbol =
    new Intl.NumberFormat('en', { style: 'currency', currency, currencyDisplay: 'narrowSymbol' })
      .formatToParts(0)
      .find((part) => part.type === 'currency')?.value ?? currency
  const isBefore = /[$£¥₩₹₱฿₦₪]/.test(symbol) || (symbol === '€' && shop.numberFormat === '1,234.56')
  if (!isBefore) return `${amount} ${symbol}`
  return amount.startsWith('-') ? `-${symbol}${amount.slice(1)}` : `${symbol}${amount}`
}

/** Hours, minutes and seconds, for things that happen right now. */
export const formatClock = (value: string) => new Date(value).toLocaleTimeString('en-GB', { timeZone: shop.timeZone })

export const formatTime = (value: string) =>
  new Date(value).toLocaleString(language, { dateStyle: 'medium', timeStyle: 'short', timeZone: shop.timeZone })

/** The same moment, in a form that every spreadsheet understands. */
export const formatSheetTime = (value: string) =>
  new Date(value).toLocaleString('sv', { dateStyle: 'short', timeStyle: 'short', timeZone: shop.timeZone })

export const shopDecimals = () => shop.currencyDecimals

/** With the year, such as on a box. */
export const formatDate = (day: string) => formatDay(day, { day: 'numeric', month: 'short', year: 'numeric' })
export const formatDay = (day: string, options: Intl.DateTimeFormatOptions = { day: 'numeric', month: 'short', weekday: 'short' }) =>
  new Intl.DateTimeFormat(language, { ...options, timeZone: 'UTC' }).format(new Date(`${day}T00:00:00Z`))

