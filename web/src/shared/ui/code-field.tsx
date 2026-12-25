import { useState } from 'react'
import { t } from '../i18n/t'
import { say } from '../i18n/say'

interface Props {
  /** The code that counts now, or that does nothing. */
  code: string
  onChange: (code: string) => void
  /** Why it does nothing. */
  problem?: string | null
  /** What the customer gets for it. */
  name?: string
}

/** One code for one order. */
export function CodeField({ code, onChange, problem, name }: Props) {
  const [typed, setTyped] = useState('')
  if (code)
    return (
      <div className="code-field">
        <p>
          <strong>{code}</strong>
          {name && <span className="muted"> {name}</span>}{' '}
          <button type="button" className="plain" onClick={() => onChange('')}>
            {t('Remove the code')}
          </button>
        </p>
        {problem && (
          <p className="error" role="alert">
            {say(problem)}
          </p>
        )}
      </div>
    )
  const use = () => {
    if (!typed.trim()) return
    onChange(typed.trim().toUpperCase())
    setTyped('')
  }
  return (
    <details className="code-field">
      <summary>{t('I have a code')}</summary>
      <div className="code-entry">
        <input
          aria-label={t('Code')}
          value={typed}
          maxLength={30}
          autoComplete="off"
          autoCapitalize="characters"
          onChange={(e) => setTyped(e.target.value)}
          // Whoever goes on without the button wants the code, too.
          onBlur={use}
          onKeyDown={(e) => {
            if (e.key !== 'Enter') return
            // The order itself waits for its own button.
            e.preventDefault()
            use()
          }}
        />
        <button type="button" className="button second secondary" onClick={use}>
          {t('Use')}
        </button>
      </div>
    </details>
  )
}
