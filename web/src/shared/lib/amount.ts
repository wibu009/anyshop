// Amounts are decimal texts, such as 20000 or 12.50. They never become floating point numbers.

/** An amount as the currency has it. */
export const isAmount = (text: string, decimals: number) => (decimals === 0 ? /^\d{1,12}$/ : new RegExp(`^\\d{1,12}(\\.\\d{1,${decimals}})?$`)).test(text)

const units = (text: string, decimals: number) => {
  const [whole = '0', fraction = ''] = text.split('.')
  return BigInt(whole + fraction.padEnd(decimals, '0'))
}

export const isLess = (a: string, b: string, decimals: number) => units(a, decimals) < units(b, decimals)

/** The difference of two amounts, exactly. The first one is not smaller. */
export function subtract(a: string, b: string, decimals: number) {
  const text = String(units(a, decimals) - units(b, decimals)).padStart(decimals + 1, '0')
  return decimals === 0 ? text : `${text.slice(0, -decimals)}.${text.slice(-decimals)}`
}
