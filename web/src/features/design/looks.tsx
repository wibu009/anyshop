import { useEffect, type CSSProperties } from 'react'
import type { Field } from './types'
import { complete } from './types'
import type { Item, Preset } from '../configuration/types'
import { fontFamily, loadFonts } from '../../shop/theme'
import type { Theme } from '../../shop/types'
import { t } from '../../shared/i18n/t'
import { say } from '../../shared/i18n/say'

const radii: Record<string, string> = { arch: '99px 99px 3px 3px', circle: '50%', blob: '58% 42% 38% 62% / 52% 46% 54% 48%', photo: '1px' }

/** A small shop, drawn from the values of the look. */
function LookPicture({ theme }: { theme: Record<string, string> }) {
  const radius = Math.min(Number(theme.radius) / 2.5, 9)
  const button = { pill: 99, square: 0, same: radius }[theme.buttonShape as 'pill'] ?? radius
  return (
    <span className="look-picture" style={{ background: theme.page, color: theme.text } as CSSProperties} aria-hidden="true">
      <span className="look-header" style={{ background: theme.headerBackground, borderColor: theme.line }}>
        <i style={{ background: theme.headerText }} />
        <i style={{ background: theme.headerText }} />
      </span>
      <strong
        style={{
          fontFamily: fontFamily(theme.headingFont),
          fontWeight: Number(theme.headingWeight),
          textTransform: theme.headingCase === 'upper' ? 'uppercase' : 'none',
          letterSpacing: `${theme.letterSpacing}em`,
          textAlign: theme.cardAlign === 'center' ? 'center' : 'left',
        }}
      >
        {t('Hello')}
      </strong>
      <span className="look-cards">
        {[theme.accent, theme.highlight, theme.footerBackground].map((color, i) => (
          <i
            key={i}
            style={{
              background: color,
              borderRadius: radii[theme.frame!] ?? radius,
              border: theme.frame === 'photo' ? '3px solid #fffdf8' : Number(theme.borderWidth) > 1 ? `1.5px solid ${theme.line}` : 0,
              rotate: String(theme.crooked) === 'true' ? `${[-4, 3, -2][i]}deg` : undefined,
              aspectRatio: theme.frame === 'circle' ? '1' : theme.imageShape,
            }}
          />
        ))}
      </span>
      <span className="look-button" style={{ background: theme.buttonStyle === 'outline' ? 'none' : theme.accent, borderColor: theme.accent, borderRadius: button, alignSelf: theme.cardAlign === 'center' ? 'center' : 'start' }} />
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
          <button key={preset.key} type="button" className="look" title={say(preset.description)} onClick={() => onChoose(preset.theme!)}>
            <LookPicture theme={complete(fields, preset.theme!) as Record<string, string>} />
            {say(preset.name)}
          </button>
        ))}
    </div>
  )
}
