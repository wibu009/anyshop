/** Adds decimal texts exactly. The server does everything that counts; this only shows a sum before sending it. */
export function addAmounts(amounts: string[]) {
  const digits = Math.max(0, ...amounts.map((a) => a.split('.')[1]?.length ?? 0))
  const sum = amounts.reduce((total, amount) => {
    const [whole = '0', fraction = ''] = amount.split('.')
    return total + BigInt(whole + fraction.padEnd(digits, '0'))
  }, 0n)
  const text = String(sum).padStart(digits + 1, '0')
  return digits === 0 ? text : `${text.slice(0, -digits)}.${text.slice(-digits)}`
}
