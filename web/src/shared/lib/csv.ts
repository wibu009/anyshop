/** One cell. A text that starts like a formula would be calculated by the spreadsheet, and people write product names. */
function cell(value: string | number | null) {
  const text = String(value ?? '')
  const isNumber = /^-?\d+(\.\d+)?$/.test(text)
  const safe = !isNumber && /^[=+\-@\t\r]/.test(text) ? `'${text}` : text
  return /[",\n\r]/.test(safe) ? `"${safe.replaceAll('"', '""')}"` : safe
}

/** Starts a download that every spreadsheet can open. */
export function downloadCsv(name: string, rows: (string | number | null)[][]) {
  // The mark at the start tells Excel that the letters are Unicode.
  const text = `\ufeff${rows.map((row) => row.map(cell).join(',')).join('\r\n')}\r\n`
  download(`${name}.csv`, new Blob([text], { type: 'text/csv' }))
}

export function download(name: string, content: Blob) {
  const link = document.createElement('a')
  link.href = URL.createObjectURL(content)
  link.download = name
  link.click()
  setTimeout(() => URL.revokeObjectURL(link.href), 10_000)
}
