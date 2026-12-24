import type { Wish } from './use-draft-activity'
import { formatClock } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'
import { say } from '../../shared/i18n/say'

export interface Step {
  at: string
  text: string
}

/** An AI in the shop says every few seconds that it is alive. */
const silence = 60_000

const since = (value: string) => {
  const seconds = Math.max(0, Math.round((Date.now() - Date.parse(value)) / 1000))
  return seconds < 90 ? `${seconds} s` : t('{minutes} minutes', { minutes: Math.round(seconds / 60) })
}

/** What the AI did, one line for each step. The last line says what it does now. */
export function WishSteps({ steps, status, movedAt, isInShop }: { steps: Step[]; status: Wish['status']; movedAt: string; isInShop: boolean }) {
  const last = steps.at(-1)
  return (
    <ol className="steps">
      {steps.map((step) => (
        <li key={step.at + step.text}>
          <time dateTime={step.at}>{formatClock(step.at)}</time> {say(step.text)}
        </li>
      ))}
      {status === 'Working' && (
        <li className="now">
          {isInShop && Date.now() - Date.parse(movedAt) > silence ? t('No sign of life for {movedAt}. Another AI goes on after 10 minutes.', { movedAt: since(movedAt) }) : t('Thinking for {at}…', { at: since(last?.at ?? movedAt) })}
        </li>
      )}
    </ol>
  )
}
