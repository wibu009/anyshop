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

/** The same for amounts that can be negative, such as a day on which more came back than was sold. */
export function addSigned(amounts: string[]) {
  const [plus, minus] = [addAmounts(amounts.filter((a) => !a.startsWith('-'))), addAmounts(amounts.filter((a) => a.startsWith('-')).map((a) => a.slice(1)))]
  const digits = Math.max(plus.split('.')[1]?.length ?? 0, minus.split('.')[1]?.length ?? 0)
  const units = (text: string) => BigInt((text.split('.')[0] ?? '0') + (text.split('.')[1] ?? '').padEnd(digits, '0'))
  const difference = units(plus) - units(minus)
  const text = String(difference < 0n ? -difference : difference).padStart(digits + 1, '0')
  return (difference < 0n ? '-' : '') + (digits === 0 ? text : `${text.slice(0, -digits)}.${text.slice(-digits)}`)
}

export const subtractAmount = (from: string, amount: string) => addSigned([from, `-${amount}`])

/** How much cheaper it is. Rounded down, so nobody promises too much, but 19.999999 is 20 for everybody but a computer. */
export const percentOff = (price: string, regular: string) => Math.floor(Number(((1 - Number(price) / Number(regular)) * 100).toFixed(6)))
