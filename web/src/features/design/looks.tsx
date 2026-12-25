import { useEffect, type CSSProperties } from 'react'
import type { Field } from './types'
import { complete } from './types'
import type { Item, Preset } from '../configuration/types'
import { fontFamily, loadFonts } from '../../shop/theme'
import type { Theme } from '../../shop/types'
import { say } from '../../shared/i18n/say'

const radii: Record<string, string> = { arch: '99px 99px 3px 3px', circle: '50%', blob: '58% 42% 38% 62% / 52% 46% 54% 48%', photo: '1px' }

/** A small shop, drawn from the values of the look, with its name as the title. */
function LookPicture({ theme, name }: { theme: Record<string, string>; name: string }) {
  const radius = Math.min(Number(theme.radius) / 2.5, 9)
  const button = { pill: 99, square: 0, same: radius }[theme.buttonShape as 'pill'] ?? radius
  const isCentered = theme.cardAlign === 'center'
  return (
    <span className="look-picture" data-center={isCentered || undefined} style={{ background: theme.page, color: theme.text } as CSSProperties}>
      <span className="look-header" style={{ background: theme.headerBackground, borderColor: theme.line, color: theme.headerText }} aria-hidden="true">
        <i /> <i /> <i />
      </span>
      <strong
        style={{
          fontFamily: fontFamily(theme.headingFont),
          fontWeight: Number(theme.headingWeight),
          textTransform: theme.headingCase === 'upper' ? 'uppercase' : 'none',
          letterSpacing: `${theme.letterSpacing}em`,
        }}
      >
        {name}
      </strong>
      <span className="look-button" aria-hidden="true" style={{ background: theme.buttonStyle === 'outline' ? 'none' : theme.accent, borderColor: theme.accent, borderRadius: button }}>
        <i style={{ background: theme.buttonStyle === 'outline' ? theme.accent : theme.onAccent }} />
      </span>
      <span className="look-cards" aria-hidden="true">
        {[theme.accent, theme.highlight, theme.footerBackground].map((color, i) => (
          <i
            key={i}
            style={{
              background: `linear-gradient(155deg, color-mix(in oklab, ${color} 72%, ${theme.page}), ${color})`,
              borderRadius: radii[theme.frame!] ?? `${radius}px ${radius}px 0 0`,
              border: theme.frame === 'photo' ? '3px solid #fffdf8' : Number(theme.borderWidth) > 1 ? `1.5px solid ${theme.line}` : 0,
              rotate: String(theme.crooked) === 'true' ? `${[-4, 3, -2][i]}deg` : undefined,
              aspectRatio: theme.frame === 'circle' ? '1' : theme.imageShape,
            }}
          />
        ))}
      </span>
    </span>
  )
}

/** @param chosen The look of the shop now, so people see which one they have. */
export function LookChoices({ presets, fields, chosen, onChoose }: { presets: Preset[]; fields: Field[]; chosen?: Item; onChoose: (theme: Item) => void }) {
  useEffect(() => presets.forEach((p) => p.theme && loadFonts(p.theme as Theme)), [presets])
  const now = chosen && (complete(fields, chosen) as Record<string, string>)
  return (
    <div className="looks">
      {presets
        .filter((p) => p.kind === 'Look' && p.theme)
        .map((preset) => {
          const theme = complete(fields, preset.theme!) as Record<string, string>
          const isChosen = now !== undefined && ['page', 'accent', 'headingFont', 'frame', 'header'].every((key) => now[key] === theme[key])
          return (
            <button key={preset.key} type="button" className="look" title={say(preset.description)} aria-current={isChosen || undefined} onClick={() => onChoose(preset.theme!)}>
              <LookPicture theme={theme} name={say(preset.name)} />
            </button>
          )
        })}
    </div>
  )
}
