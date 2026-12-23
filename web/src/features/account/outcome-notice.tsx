import type { ChangeOutcome } from './types'
import { formatTime } from '../../shared/lib/format'

/** Says whether a change is in effect or has to wait. */
export function OutcomeNotice({ outcome }: { outcome?: ChangeOutcome }) {
  if (!outcome) return null
  return outcome.waitsUntil ? (
    <div className="warning" role="status">
      This change waits until {formatTime(outcome.waitsUntil)}, so you can still stop it if someone else asked for it. The
      owner got a message. See <a href="#/security">Security</a>.
    </div>
  ) : (
    <div className="success" role="status">
      Saved. The change is in effect.
    </div>
  )
}
