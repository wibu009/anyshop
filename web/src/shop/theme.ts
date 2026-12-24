import type { CSSProperties } from 'react'
import { isDark } from './color'
import type { Theme } from './types'

const sans = 'system-ui, sans-serif'

/** Each font is loaded only when a theme uses it. All of them have Vietnamese letters. */
const fonts: Record<string, { family: string; load: () => Promise<unknown> }> = {
  system: { family: sans, load: () => Promise.resolve() },
  inter: { family: `'Inter Variable', ${sans}`, load: () => import('@fontsource-variable/inter') },
  'be-vietnam': {
    family: `'Be Vietnam Pro', ${sans}`,
    load: () =>
      Promise.all([
        import('@fontsource/be-vietnam-pro/400.css'),
        import('@fontsource/be-vietnam-pro/600.css'),
        import('@fontsource/be-vietnam-pro/800.css'),
      ]),
  },
  manrope: { family: `'Manrope Variable', ${sans}`, load: () => import('@fontsource-variable/manrope') },
  'space-grotesk': { family: `'Space Grotesk Variable', ${sans}`, load: () => import('@fontsource-variable/space-grotesk') },
  bricolage: { family: `'Bricolage Grotesque Variable', ${sans}`, load: () => import('@fontsource-variable/bricolage-grotesque') },
  archivo: { family: `'Archivo Variable', ${sans}`, load: () => import('@fontsource-variable/archivo') },
  lora: { family: "'Lora Variable', Georgia, serif", load: () => import('@fontsource-variable/lora') },
  fraunces: { family: "'Fraunces Variable', Georgia, serif", load: () => import('@fontsource-variable/fraunces') },
  playfair: { family: "'Playfair Display Variable', Georgia, serif", load: () => import('@fontsource-variable/playfair-display') },
  'source-serif': { family: "'Source Serif 4 Variable', Georgia, serif", load: () => import('@fontsource-variable/source-serif-4') },
  'jetbrains-mono': { family: "'JetBrains Mono Variable', monospace", load: () => import('@fontsource-variable/jetbrains-mono') },
  baloo: {
    family: `'Baloo 2', ${sans}`,
    load: () => Promise.all([import('@fontsource/baloo-2/400.css'), import('@fontsource/baloo-2/800.css')]),
  },
  nunito: { family: `'Nunito Variable', ${sans}`, load: () => import('@fontsource-variable/nunito') },
  lexend: { family: `'Lexend Variable', ${sans}`, load: () => import('@fontsource-variable/lexend') },
  oswald: { family: `'Oswald Variable', 'Arial Narrow', ${sans}`, load: () => import('@fontsource-variable/oswald') },
  anton: { family: `'Anton', Impact, ${sans}`, load: () => import('@fontsource/anton') },
  unbounded: { family: `'Unbounded Variable', ${sans}`, load: () => import('@fontsource-variable/unbounded') },
  'chakra-petch': {
    family: `'Chakra Petch', ${sans}`,
    load: () => Promise.all([import('@fontsource/chakra-petch/400.css'), import('@fontsource/chakra-petch/700.css')]),
  },
  bungee: { family: `'Bungee', ${sans}`, load: () => import('@fontsource/bungee') },
  cormorant: { family: "'Cormorant Variable', Georgia, serif", load: () => import('@fontsource-variable/cormorant') },
  'dancing-script': { family: "'Dancing Script Variable', cursive", load: () => import('@fontsource-variable/dancing-script') },
  'patrick-hand': { family: "'Patrick Hand', cursive", load: () => import('@fontsource/patrick-hand') },
}

export function loadFonts(theme: Theme) {
  for (const key of new Set([theme.headingFont, theme.bodyFont])) {
    // A shop without its font still works, so a failed download is no error.
    fonts[String(key)]?.load().catch(() => undefined)
  }
}

export const fontFamily = (key: unknown) => fonts[String(key)]?.family ?? sans

const shadows: Record<string, string> = {
  none: 'none',
  soft: '0 1px 2px rgb(0 0 0 / 6%), 0 8px 24px -12px rgb(0 0 0 / 22%)',
  deep: '0 2px 4px rgb(0 0 0 / 10%), 0 24px 48px -20px rgb(0 0 0 / 45%)',
  hard: '4px 4px 0 var(--text)',
  glow: '0 0 0 1px color-mix(in srgb, var(--accent) 30%, transparent), 0 10px 40px -14px var(--accent)',
}

/** Everything in the style sheet of the shop builds on these values. */
export function themeStyle(theme: Theme): CSSProperties {
  const px = (key: string) => `${theme[key]}px`
  const radius = Number(theme.radius)
  const scale = Number(theme.headingScale)
  const button: Record<string, string> = { same: px('radius'), square: '0', pill: '999px' }
  return {
    colorScheme: isDark(String(theme.page)) ? 'dark' : 'light',
    '--page': theme.page,
    // Maps come as light pictures.
    '--map-filter': isDark(String(theme.page)) ? 'invert(1) hue-rotate(180deg) brightness(.85) contrast(.9)' : 'none',
    '--surface': theme.surface,
    '--text': theme.text,
    '--muted': theme.muted,
    '--line': theme.line,
    '--accent': theme.accent,
    // The same once more. A block with a dark background changes those above, but a light card on it needs these.
    '--card-muted': theme.muted,
    '--card-line': theme.line,
    '--card-accent': theme.accent,
    '--on-accent': theme.onAccent,
    '--highlight': theme.highlight,
    '--header': theme.headerBackground,
    '--on-header': theme.headerText,
    '--footer': theme.footerBackground,
    '--on-footer': theme.footerText,
    '--heading-font': fontFamily(theme.headingFont),
    '--body-font': fontFamily(theme.bodyFont),
    '--text-size': `${Number(theme.textSize) / 16}rem`,
    '--line-height': theme.lineHeight,
    '--heading-weight': theme.headingWeight,
    '--heading-case': theme.headingCase === 'upper' ? 'uppercase' : 'none',
    '--tracking': `${theme.letterSpacing}em`,
    '--h4': `${scale}rem`,
    '--h3': `${scale ** 2}rem`,
    '--h2': `${scale ** 3}rem`,
    '--h1': `${scale ** 5}rem`,
    '--h0': `${scale ** 7}rem`,
    '--radius': `${radius}px`,
    '--radius-small': `${Math.min(radius, 12) / 2}px`,
    '--button-radius': button[String(theme.buttonShape)] ?? px('radius'),
    '--border': px('borderWidth'),
    '--shadow': shadows[String(theme.shadow)] ?? 'none',
    '--page-width': px('pageWidth'),
    '--gap': `${theme.spacing}rem`,
    '--columns': theme.columns,
    '--ratio': theme.imageShape,
    '--fit': theme.imageFit,
    '--logo-height': px('logoHeight'),
  } as CSSProperties
}

/** Choices that change more than one value are attributes, so the style sheet can react to them. */
export const themeAttributes = (theme: Theme) => ({
  'data-button': theme.buttonStyle,
  'data-pattern': theme.pattern,
  'data-motion': theme.motion,
  'data-hover': theme.hover,
  'data-card': theme.card,
  'data-card-align': theme.cardAlign,
  'data-frame': theme.frame,
  'data-crooked': theme.crooked,
  'data-backdrop': theme.backdrop,
})
