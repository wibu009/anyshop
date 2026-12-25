/** Without letters that look like digits, as the server knows them. */
const signs = '23456789ABCDEFGHJKLMNPQRSTUVWXYZ'

/** Chosen here and not by the server, so a lost answer never leaves a card that nobody can use. */
export const newGiftCode = () => showGiftCode(Array.from(crypto.getRandomValues(new Uint8Array(16)), (n) => signs[n % signs.length]).join(''))

/** In groups of four, because people read and type it. */
export const showGiftCode = (code: string) => code.match(/.{1,4}/g)?.join('-') ?? code

/** As it is on the printed card. */
export const isGiftCode = (text: string) => /^([2-9A-HJ-NP-Z]{4}-){3}[2-9A-HJ-NP-Z]{4}$/i.test(text.trim())
