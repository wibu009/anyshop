import type { Item } from '../features/configuration/types'
import { contrast, lettersOn } from './color'
import { t } from '../shared/i18n/t'

const clamp = (value: number) => Math.min(1, Math.max(0, value))
const gamma = (value: number) => (value <= 0.0031308 ? 12.92 * value : 1.055 * value ** (1 / 2.4) - 0.055)
const linear = (value: number) => (value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4)

/** From lightness, strength and hue, which people understand, to the color of a screen. The formulas are those of OKLCH. */
function hex(l: number, c: number, h: number) {
  const [a, b] = [c * Math.cos((h * Math.PI) / 180), c * Math.sin((h * Math.PI) / 180)]
  const [x, y, z] = [l + 0.3963377774 * a + 0.2158037573 * b, l - 0.1055613458 * a - 0.0638541728 * b, l - 0.0894841775 * a - 1.291485548 * b].map((v) => v ** 3) as [number, number, number]
  return `#${[4.0767416621 * x - 3.3077115913 * y + 0.2309699292 * z, -1.2684380046 * x + 2.6097574011 * y - 0.3413193965 * z, -0.0041960863 * x - 0.7034186147 * y + 1.707614701 * z]
    .map((v) => Math.round(clamp(gamma(clamp(v))) * 255).toString(16).padStart(2, '0'))
    .join('')}`
}

function parts(color: string) {
  const [r, g, b] = [1, 3, 5].map((i) => linear(parseInt(color.slice(i, i + 2), 16) / 255)) as [number, number, number]
  const x = Math.cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b)
  const y = Math.cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b)
  const z = Math.cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b)
  const [p, q] = [1.9779984951 * x - 2.428592205 * y + 0.4505937099 * z, 0.0259040371 * x + 0.7827717662 * y - 0.808675766 * z]
  return { l: 0.2104542553 * x + 0.793617785 * y - 0.0040720468 * z, c: Math.hypot(p, q), h: ((Math.atan2(q, p) * 180) / Math.PI + 360) % 360 }
}

export const moods = { light: t('Light'), paper: t('Paper'), colorful: t('Colorful'), dark: t('Dark') }
export type Mood = keyof typeof moods

/** Makes the color darker or lighter until it can be read on all backgrounds. */
function readable(l: number, c: number, h: number, backgrounds: string[], by: number) {
  for (let step = l; step > 0.02 && step < 0.995; step += by) {
    const color = hex(step, c, h)
    if (backgrounds.every((b) => contrast(color, b) >= 4.6)) return color
  }
  return lettersOn(...backgrounds)
}

/** All twelve colors of a shop from one. Whatever the color is, everything can be read. */
export function paletteFrom(color: string, mood: Mood): Item {
  const { l, c, h } = parts(color)
  const strong = Math.min(c, 0.21)
  const [pageL, surfaceL, pageC] = { light: [0.99, 1, 0.003], paper: [0.955, 0.985, 0.02], colorful: [0.91, 0.975, Math.min(0.065, strong)], dark: [0.19, 0.25, Math.min(0.035, strong)] }[mood] as [number, number, number]
  const [page, surface] = [hex(pageL, pageC, h), hex(surfaceL, surfaceL === 1 ? 0 : pageC * 0.7, h)]
  const isDark = mood === 'dark'
  const by = isDark ? 0.01 : -0.01
  const text = readable(isDark ? 0.95 : 0.24, Math.min(0.045, strong), h, [page, surface], by)
  const accentOn = (backgrounds: string[]) => readable(isDark ? Math.max(l, 0.72) : Math.min(l, 0.62), strong, h, backgrounds, by)
  // Some blocks have a little of the accent in their background, and everything has to be readable there, too.
  let accent = accentOn([page, surface])
  // Another accent makes another background, so it takes a few rounds until both fit.
  for (let round = 0; round < 4; round++) accent = accentOn([page, surface, mix(accent, page, 0.12)])
  const tint = mix(accent, page, 0.12)
  const footer = isDark ? hex(0.13, pageC, h) : hex(0.26, Math.min(0.07, strong), h)
  const header = mood === 'colorful' ? accent : page
  return {
    page,
    surface,
    text,
    muted: readable(isDark ? 0.75 : 0.48, Math.min(0.04, strong), h, [page, surface, tint], by),
    line: hex(isDark ? 0.36 : pageL - 0.09, pageC * 1.4, h),
    accent,
    onAccent: lettersOn(accent),
    // A second color from the other side of the wheel, for small marks.
    highlight: readable(isDark ? 0.76 : 0.56, Math.max(0.13, strong * 0.9), (h + 150) % 360, [page, surface, tint], by),
    headerBackground: header,
    headerText: header === page ? text : lettersOn(header),
    footerBackground: footer,
    footerText: lettersOn(footer),
  }
}

/** The same as color-mix() in the style sheet. */
function mix(a: string, b: string, part: number) {
  const at = (color: string, i: number) => parseInt(color.slice(i, i + 2), 16)
  return `#${[1, 3, 5].map((i) => Math.round(at(a, i) * part + at(b, i) * (1 - part)).toString(16).padStart(2, '0')).join('')}`
}

const pick = <T>(all: T[]) => all[Math.floor(Math.random() * all.length)]!

/** A ready look with colors that nobody has seen on it before. */
export function surprise(looks: Item[]): Item {
  const color = hex(0.45 + Math.random() * 0.25, 0.08 + Math.random() * 0.13, Math.random() * 360)
  return { ...pick(looks), ...paletteFrom(color, pick(Object.keys(moods) as Mood[])) }
}
