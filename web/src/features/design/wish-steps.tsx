import type { Wish } from './use-draft-activity'
import { formatClock } from '../../shared/lib/format'

export interface Step {
  at: string
  text: string
}

/** An AI in the shop says every few seconds that it is alive. */
const silence = 60_000

const since = (value: string) => {
  const seconds = Math.max(0, Math.round((Date.now() - Date.parse(value)) / 1000))
  return seconds < 90 ? `${seconds} s` : `${Math.round(seconds / 60)} minutes`
}

/** What the AI did, one line for each step. The last line says what it does now. */
export function WishSteps({ steps, status, movedAt, isInShop }: { steps: Step[]; status: Wish['status']; movedAt: string; isInShop: boolean }) {
  const last = steps.at(-1)
  return (
    <ol className="steps">
      {steps.map((step) => (
        <li key={step.at + step.text}>
          <time dateTime={step.at}>{formatClock(step.at)}</time> {step.text}
        </li>
      ))}
      {status === 'Working' && (
        <li className="now">
          {isInShop && Date.now() - Date.parse(movedAt) > silence ? `No sign of life for ${since(movedAt)}. Another AI goes on after 10 minutes.` : `Thinking for ${since(last?.at ?? movedAt)}…`}
        </li>
      )}
    </ol>
  )
}
