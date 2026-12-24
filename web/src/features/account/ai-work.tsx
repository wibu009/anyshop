import { useEffect } from 'react'
import { WishSteps, type Step } from '../design/wish-steps'
import type { Wish } from '../design/use-draft-activity'
import { useLoad } from '../../shared/hooks/use-load'
import { formatTime } from '../../shared/lib/format'

export interface AiWork {
  id: string
  draftId: string
  text: string
  status: Wish['status']
  answer: string | null
  by: string | null
  workerId: string | null
  askedBy: string
  tokens: number
  createdAt: string
  movedAt: string
  steps: Step[]
}

const states: Record<Wish['status'], [string, string | undefined]> = {
  Waiting: ['Waits', 'wait'],
  Working: ['Works on it', 'wait'],
  Done: ['Done', 'good'],
  Cancelled: ['Ended', undefined],
  Declined: ['Said no', undefined],
}

/** Looks every few seconds as long as the page is open. */
export function useAiWork() {
  const { data, error, reload } = useLoad<AiWork[]>('/ai-employees/work')
  useEffect(() => {
    let timer: ReturnType<typeof setTimeout>
    let isGone = false
    // The next question waits for the answer, so a slow connection still shows something.
    const next = async () => {
      if (!document.hidden) await reload()
      if (!isGone) timer = setTimeout(() => void next(), 3000)
    }
    timer = setTimeout(() => void next(), 3000)
    return () => {
      isGone = true
      clearTimeout(timer)
    }
  }, [reload])
  return { work: data, error }
}

/** Everything the AIs do now and did last, step by step. */
export function AiWorkList({ work }: { work: AiWork[] }) {
  return (
    <section className="job" aria-labelledby="work">
      <h2 id="work">What they do and did</h2>
      <p className="muted">
        Open one to see its steps. An AI on your computer only shows what it changed. This list is about the design. Suggestions are under <a href="#/reorder">What to reorder</a>, and what was set up in a chat is in the <a href="#/audit-log">audit log</a>.
      </p>
      {work.length === 0 && <p>Nobody asked for anything yet.</p>}
      <div className="work-list">
        {work.map((item) => (
          <details key={item.id} open={item.status === 'Working' || undefined}>
            <summary>
              <span className="state" data-tone={states[item.status][1]}>
                {states[item.status][0]}
              </span>
              <span className="wish">{item.text}</span>
              <small className="muted">
                {item.by && `${item.by}, `}
                {formatTime(item.createdAt)}
              </small>
            </summary>
            <p>{item.text}</p>
            <WishSteps steps={item.steps} status={item.status} movedAt={item.movedAt} isInShop={item.workerId !== null} />
            {item.answer && <blockquote>{item.answer}</blockquote>}
            <p className="muted">
              {item.askedBy} asked.{item.tokens > 0 && ` It used about ${new Intl.NumberFormat('en').format(item.tokens)} tokens.`} <a href={`#/design/${item.draftId}`}>Open the draft</a>
            </p>
          </details>
        ))}
      </div>
    </section>
  )
}
