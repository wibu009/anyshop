import type { Field } from './types'
import { complete } from './types'
import type { Item, Preset } from '../configuration/types'
import { fontFamily } from '../../shop/theme'

/** A small picture of a look, drawn from its own values. */
export function LookChoices({ presets, fields, onChoose }: { presets: Preset[]; fields: Field[]; onChoose: (theme: Item) => void }) {
  return (
    <div className="looks">
      {presets
        .filter((p) => p.kind === 'Look' && p.theme)
        .map((preset) => {
          const t = complete(fields, preset.theme!) as Record<string, string>
          return (
            <button key={preset.key} type="button" className="look" title={preset.description} onClick={() => onChoose(preset.theme!)}>
              <span className="look-picture" style={{ background: t.page, color: t.text, borderColor: t.line }} aria-hidden="true">
                <span style={{ background: t.headerBackground, borderColor: t.line }} />
                <strong style={{ fontFamily: fontFamily(t.headingFont), fontWeight: Number(t.headingWeight), textTransform: t.headingCase === 'upper' ? 'uppercase' : 'none' }}>
                  Aa
                </strong>
                <i style={{ background: t.accent, borderRadius: t.buttonShape === 'pill' ? 99 : Number(t.radius) / 2 }} />
                <i style={{ background: t.surface, borderRadius: Number(t.radius) / 2, border: `1px solid ${t.line}` }} />
              </span>
              {preset.name}
            </button>
          )
        })}
    </div>
  )
}
