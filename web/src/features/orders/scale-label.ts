/** What a scale prints on a bag. The server reads it the same way, in ScaleLabel.cs. */
export function readScaleLabel(code: string, prefix: string | undefined) {
  if (!prefix || prefix === 'Off' || !/^\d{13}$/.test(code) || !code.startsWith(prefix)) return undefined
  const sum = [...code].reduce((total, digit, i) => total + Number(digit) * (i % 2 === 0 ? 1 : 3), 0)
  const grams = Number(code.slice(7, 12))
  return sum % 10 === 0 && grams > 0 ? { product: code.slice(2, 7), quantity: String(grams / 1000) } : undefined
}
