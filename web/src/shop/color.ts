const channel = (hex: string, at: number) => {
  const c = parseInt(hex.slice(at, at + 2), 16) / 255
  return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4
}

export const isDark = (hex: string) => luminance(hex) < 0.18

const luminance = (hex: string) => 0.2126 * channel(hex, 1) + 0.7152 * channel(hex, 3) + 0.0722 * channel(hex, 5)

/** How well two colors can be told apart, from 1 to 21. Text needs 4.5. */
export function contrast(a: string, b: string) {
  const [x, y] = [luminance(a), luminance(b)]
  return (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05)
}

/** Dark or light letters, whichever can be read better on all of the colors. */
export function lettersOn(...backgrounds: string[]) {
  const worst = (letters: string) => Math.min(...backgrounds.map((b) => contrast(letters, b)))
  return worst('#16140f') >= worst('#ffffff') ? '#16140f' : '#ffffff'
}
