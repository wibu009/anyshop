const field = (id: string, value: string) => `${id}${String(value.length).padStart(2, '0')}${value}`

/** CRC-16/CCITT-FALSE. */
function checksum(text: string) {
  let crc = 0xffff
  for (const character of text) {
    crc ^= character.charCodeAt(0) << 8
    for (let bit = 0; bit < 8; bit++) crc = (crc & 0x8000 ? (crc << 1) ^ 0x1021 : crc << 1) & 0xffff
  }
  return crc.toString(16).toUpperCase().padStart(4, '0')
}

/**
 * The text of a VietQR code, which Vietnamese banking apps read to fill in a transfer. The server makes the same one for
 * the web shop (VietQr.cs), but a till has to make it without a connection.
 */
export function vietQr(bankCode: string | null, accountNumber: string, amount: string, currency: string, message: string) {
  if (!bankCode || currency !== 'VND' || !/^[1-9]\d*$/.test(amount) || accountNumber.length > 19) return undefined
  const bank = field('00', bankCode) + field('01', accountNumber)
  const account = field('00', 'A000000727') + field('01', bank) + field('02', 'QRIBFTTA')
  const text = field('00', '01') + field('01', '12') + field('38', account) + field('53', '704') + field('54', amount) + field('58', 'VN') + field('62', field('08', message)) + '6304'
  return text + checksum(text)
}
