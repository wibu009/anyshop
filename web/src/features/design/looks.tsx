import { useEffect, type CSSProperties } from 'react'
import type { Field } from './types'
import { complete } from './types'
import type { Item, Preset } from '../configuration/types'
import { fontFamily, loadFonts } from '../../shop/theme'
import type { Theme } from '../../shop/types'

const radii: Record<string, string> = { arch: '99px 99px 3px 3px', circle: '50%', blob: '58% 42% 38% 62% / 52% 46% 54% 48%', photo: '1px' }

/** A small shop, drawn from the values of the look. */
function LookPicture({ theme }: { theme: Record<string, string> }) {
  const t = theme
  const radius = Math.min(Number(t.radius) / 2.5, 9)
  const button = { pill: 99, square: 0, same: radius }[t.buttonShape as 'pill'] ?? radius
  return (
    <span className="look-picture" style={{ background: t.page, color: t.text } as CSSProperties} aria-hidden="true">
      <span className="look-header" style={{ background: t.headerBackground, borderColor: t.line }}>
        <i style={{ background: t.headerText }} />
        <i style={{ background: t.headerText }} />
      </span>
      <strong
        style={{
          fontFamily: fontFamily(t.headingFont),
          fontWeight: Number(t.headingWeight),
          textTransform: t.headingCase === 'upper' ? 'uppercase' : 'none',
          letterSpacing: `${t.letterSpacing}em`,
          textAlign: t.cardAlign === 'center' ? 'center' : 'left',
        }}
      >
        Hello
      </strong>
      <span className="look-cards">
        {[t.accent, t.highlight, t.footerBackground].map((color, i) => (
          <i
            key={i}
            style={{
              background: color,
              borderRadius: radii[t.frame!] ?? radius,
              border: t.frame === 'photo' ? '3px solid #fffdf8' : Number(t.borderWidth) > 1 ? `1.5px solid ${t.line}` : 0,
              rotate: String(t.crooked) === 'true' ? `${[-4, 3, -2][i]}deg` : undefined,
              aspectRatio: t.frame === 'circle' ? '1' : t.imageShape,
            }}
          />
        ))}
      </span>
      <span className="look-button" style={{ background: t.buttonStyle === 'outline' ? 'none' : t.accent, borderColor: t.accent, borderRadius: button, alignSelf: t.cardAlign === 'center' ? 'center' : 'start' }} />
    </span>
  )
}

export function LookChoices({ presets, fields, onChoose }: { presets: Preset[]; fields: Field[]; onChoose: (theme: Item) => void }) {
  useEffect(() => presets.forEach((p) => p.theme && loadFonts(p.theme as Theme)), [presets])
  return (
    <div className="looks">
      {presets
        .filter((p) => p.kind === 'Look' && p.theme)
        .map((preset) => (
          <button key={preset.key} type="button" className="look" title={preset.description} onClick={() => onChoose(preset.theme!)}>
            <LookPicture theme={complete(fields, preset.theme!) as Record<string, string>} />
            {preset.name}
          </button>
        ))}
    </div>
  )
}
