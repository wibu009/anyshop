export interface Discount {
  percent?: string
  amount?: string
}

/** Reads what a cashier types: "10%" or an amount such as "5000". The server checks the number. */
export function readDiscount(text: string): Discount | undefined {
  const clean = text.trim()
  if (!clean) return undefined
  return clean.endsWith('%') ? { percent: clean.slice(0, -1).trim() } : { amount: clean }
}
