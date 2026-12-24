import { useState } from 'react'
import type { Wish } from './use-draft-activity'
import { useUser } from '../account/user-context'
import { api } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { useLoad } from '../../shared/hooks/use-load'
import { formatTime } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'

const states: Record<Wish['status'], [text: string, tone?: string]> = {
  Waiting: ['Waiting for the AI', 'wait'],
  Working: ['The AI works on it', 'wait'],
  Done: ['Done', 'good'],
  Cancelled: ['Cancelled'],
  Declined: ['Not its job'],
}
const examples = ['Make it warm and calm, for older people. Bigger text.', 'Put our three newest products right at the top.', 'Dress the shop up for Mid-Autumn until the full moon.']
const patience = 30_000

interface Member {
  id: string
  name: string
  style: string
  state: 'Ready' | 'Busy' | 'DoneForToday' | 'Paused' | 'Stopped'
}

const memberStates = { Ready: '', Busy: ' (busy, yours is next)', DoneForToday: ' (done for today)', Paused: ' (on a break)', Stopped: ' (cannot work)' }

interface Props {
  draftId?: string
  /** The page in the preview. The AI thinks of it when somebody writes "this page". */
  page: string
  pageName: string
  wishes: Wish[]
  /** Saves what is on the screen, so the AI starts from it, and gives the draft. */
  onSave: () => Promise<string>
  onAsked: (draftId: string) => void
}

/** People say in their own words what they want. An AI worker changes the draft, and they watch. */
export function AskAi({ draftId, page, pageName, wishes, onSave, onAsked }: Props) {
  const user = useUser()
  const [text, setText] = useState('')
  const [link, setLink] = useState<{ address: string; endsAt: string }>()
  // Kept until the wish has arrived, so asking again after an error is not a second wish.
  const [id, setId] = useState(() => crypto.randomUUID())
  const { data: team } = useLoad<Member[]>('/design/team')
  const [chosen, setChosen] = useState('')
  const member = team?.find((t) => t.id === chosen)
  const { busy, error, run } = useAction()
  const open = wishes.find((w) => w.status === 'Waiting' || w.status === 'Working')
  const isLonely = open?.status === 'Waiting' && Date.now() - Date.parse(open.createdAt) > patience
  const ask = () =>
    run(async () => {
      const draft = await onSave()
      await api.post<void>(`/design/drafts/${draft}/wishes`, { id, text, page, designerId: member?.id ?? null })
      setText('')
      setId(crypto.randomUUID())
      onAsked(draft)
    })
  return (
    <>
      <h2>Ask the AI</h2>
      <form
        onSubmit={(e) => {
          e.preventDefault()
          void ask()
        }}
      >
        <div className="design-field">
          <label htmlFor="wish">What should change?</label>
          <textarea id="wish" rows={5} maxLength={2000} value={text} placeholder={examples[wishes.length % examples.length]} onChange={(e) => setText(e.target.value)} />
          <small className="muted">You look at: {pageName}. Write in your own words, in any language. You see every change here at once, and undo what you do not like. Nobody else sees it before you publish.</small>
        </div>
        {team && team.length > 1 && (
          <div className="design-field">
            <label htmlFor="who">Who should do it?</label>
            <select id="who" value={member?.id ?? ''} onChange={(e) => setChosen(e.target.value)}>
              <option value="">Whoever is free</option>
              {team.map((t) => (
                <option key={t.id} value={t.id} disabled={t.state === 'Stopped' || t.state === 'Paused'}>
                  {t.name}
                  {memberStates[t.state]}
                </option>
              ))}
            </select>
            {member?.style && <small className="muted">{member.style}</small>}
          </div>
        )}
        <button disabled={busy || open !== undefined || text.trim() === ''}>Ask</button>
      </form>
      <ErrorBox error={error} />
      {team?.length === 0 && (wishes.length === 0 || isLonely) && (
        <p className="warning">
          {isLonely ? 'No AI has taken your wish yet. ' : 'This shop employs no AI yet. Your wish waits until a worker on a computer takes it. '}
          {user.isOwner ? <a href="#/ai-employees">Employ one with a key</a> : 'The owner can employ one.'}
        </p>
      )}
      {team && team.length > 0 && isLonely && (
        <p className="warning">
          Nobody is free. {user.isOwner ? <a href="#/ai-employees">See what your AI employees do</a> : 'Wait a little, or ask the owner.'}
        </p>
      )}
      <ul className="wishes">
        {wishes.map((wish) => (
          <li key={wish.id}>
            <p>{wish.text}</p>
            <span className="state" data-tone={states[wish.status][1]}>
              {states[wish.status][0]}
            </span>{' '}
            <small className="muted">
              {wish.by && `${wish.by}, `}
              {formatTime(wish.createdAt)}
            </small>
            {wish.answer && <blockquote>{wish.answer}</blockquote>}
            {wish === open && (
              <button type="button" className="plain" disabled={busy} onClick={() => void run(async () => (await api.post<void>(`/design/wishes/${wish.id}/cancel`, {}), onAsked(draftId!)))}>
                Cancel
              </button>
            )}
          </li>
        ))}
      </ul>
      {draftId && (
        <>
          <h3>Show it to somebody</h3>
          <p className="muted">A link shows this draft without an account, for two hours. It is good for your own phone, too.</p>
          {link ? (
            <div className="design-field">
              <label htmlFor="draft-link">Until {formatTime(link.endsAt)}</label>
              <input id="draft-link" readOnly value={link.address} onFocus={(e) => e.target.select()} />
              <button type="button" className="secondary" onClick={() => void navigator.clipboard.writeText(link.address)}>
                Copy
              </button>
            </div>
          ) : (
            <button type="button" className="secondary" disabled={busy} onClick={() => void run(async () => setLink(await api.post(`/design/drafts/${draftId}/link`, {})))}>
              Make a link
            </button>
          )}
        </>
      )}
    </>
  )
}
