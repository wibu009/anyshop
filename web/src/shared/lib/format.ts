/** Formats a decimal string without turning it into a floating point number. */
export function formatNumber(value: string, maximumFractionDigits = 2) {
  return new Intl.NumberFormat('en', { maximumFractionDigits }).format(value as Intl.StringNumericLiteral)
}

export const formatMoney = (value: string, currency?: string) =>
  currency ? `${formatNumber(value)} ${currency}` : formatNumber(value)

export const formatTime = (value: string) =>
  new Date(value).toLocaleString('en', { dateStyle: 'medium', timeStyle: 'short' })
