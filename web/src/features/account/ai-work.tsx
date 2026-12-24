import { useEffect } from 'react'
import { WishSteps, type Step } from '../design/wish-steps'
import type { Wish } from '../design/use-draft-activity'
import { useLoad } from '../../shared/hooks/use-load'
import { formatTime } from '../../shared/lib/format'
import { t } from '../../shared/i18n/t'
import { language } from '../../shared/i18n/language'
import { sayExactly } from '../../shared/i18n/say'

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
  Waiting: [t('Waits'), 'wait'],
  Working: [t('Works on it'), 'wait'],
  Done: [t('Done'), 'good'],
  Cancelled: [t('Ended'), undefined],
  Declined: [t('Said no'), undefined],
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
      <h2 id="work">{t('What they do and did')}</h2>
      <p className="muted">
        {t('Open one to see its steps. An AI on your computer only shows what it changed. This list is about the design. Suggestions are under {link}, and what was set up in a chat is in the {link2}.', { link: <a href="#/reorder">{t('What to reorder')}</a>, link2: <a href="#/audit-log">{t('audit log')}</a> })}
      </p>
      {work.length === 0 && <p>{t('Nobody asked for anything yet.')}</p>}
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
            {item.answer && <blockquote>{sayExactly(item.answer)}</blockquote>}
            <p className="muted">
              {t('{askedBy} asked.{tokens} {link}', { askedBy: item.askedBy, tokens: item.tokens > 0 && ' ' + t('It used about {part} tokens.', { part: new Intl.NumberFormat(language).format(item.tokens) }), link: <a href={`#/design/${item.draftId}`}>{t('Open the draft')}</a> })}
            </p>
          </details>
        ))}
      </div>
    </section>
  )
}
