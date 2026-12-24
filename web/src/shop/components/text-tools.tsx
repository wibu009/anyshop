import { useState } from 'react'
import { local, readStored, store } from '../../shared/lib/storage'
import { t } from '../../shared/i18n/t'

const key = 'anyshop.text-size'
const sizes = [100, 118, 138]

const apply = (size: number) => void (document.documentElement.style.fontSize = size === 100 ? '' : `${size}%`)

function savedSize() {
  const size = readStored<number>(local, key)
  return size && sizes.includes(size) ? size : 100
}

/** Makes everything larger, and remembers it for the next visit. */
export function TextTools() {
  const [size, setSize] = useState(() => {
    const saved = savedSize()
    apply(saved)
    return saved
  })
  const next = sizes[(sizes.indexOf(size) + 1) % sizes.length]!
  return (
    <button
      type="button"
      className="text-tools"
      aria-label={next > size ? t('Larger text') : t('Normal text size')}
      title={next > size ? t('Larger text') : t('Normal text size')}
      onClick={() => {
        apply(next)
        store(local, key, next === 100 ? undefined : next)
        setSize(next)
      }}
    >
      A<span aria-hidden="true">{next > size ? '+' : '−'}</span>
    </button>
  )
}
