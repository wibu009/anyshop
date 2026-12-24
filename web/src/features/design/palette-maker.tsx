import { useState } from 'react'
import { moods, paletteFrom, type Mood } from '../../shop/palette'
import type { Item } from '../configuration/types'
import { t } from '../../shared/i18n/t'

/** One color is enough: the other eleven follow, and all of them can be read. */
export function PaletteMaker({ accent, onChoose }: { accent: string; onChoose: (colors: Item) => void }) {
  const [color, setColor] = useState(accent)
  return (
    <div className="palette-maker">
      <label>
        <input type="color" value={color} onChange={(e) => setColor(e.target.value)} />{' '}{t('All colors from this one')}
      </label>
      <div>
        {(Object.keys(moods) as Mood[]).map((mood) => {
          const colors = paletteFrom(color, mood) as Record<string, string>
          return (
            <button key={mood} type="button" className="palette" onClick={() => onChoose(colors)}>
              <span aria-hidden="true">
                {['page', 'surface', 'accent', 'highlight', 'text'].map((key) => (
                  <i key={key} style={{ background: colors[key] }} />
                ))}
              </span>
              {moods[mood]}
            </button>
          )
        })}
      </div>
    </div>
  )
}
