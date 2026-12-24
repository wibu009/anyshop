import { useEffect, useState, type ReactNode } from 'react'
import { AiWorkList, useAiWork } from '../ai-work'
import { ChatCard, ChatForm, type ChatKey } from '../chat-ai'
import { ConnectGuide } from '../connect-guide'
import { NewKeyBox, OutsideCard, OutsideForm, type NewKey } from '../outside-workers'
import { EmployeeCard, EmployeeForm, type Team } from '../shop-ai'
import type { AiAssistant, AiJob, AiWorker } from '../types'
import type { Configuration } from '../../configuration/types'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'

/** One job of AIs: what it is, who does it, and a button for one more. */
function Job({ id, title, text, add, onAdd, isEmpty, children }: { id: string; title: string; text: ReactNode; add: string; onAdd: () => void; isEmpty: boolean; children: ReactNode }) {
  return (
    <section className="job" aria-labelledby={id}>
      <header>
        <div>
          <h2 id={id}>{title}</h2>
          <p className="muted">{text}</p>
        </div>
        <button type="button" className="secondary" aria-label={`${add}: ${title}`} onClick={onAdd}>
          {add}
        </button>
      </header>
      {isEmpty ? <p className="nobody">{t('No AI does this yet.')}</p> : children}
    </section>
  )
}

/** Only for a job that an AI can do in both places. */
function PlaceChoice({ canKeepSecrets, onChoose, onCancel }: { canKeepSecrets: boolean; onChoose: (place: 'shop' | 'outside') => void; onCancel: () => void }) {
  return (
    <section aria-labelledby="place">
      <h2 id="place">{t('Where should it work?')}</h2>
      <div className="team">
        <button type="button" className="place" disabled={!canKeepSecrets} onClick={() => onChoose('shop')}>
          <strong>{t('In this shop')}</strong>
          <span>{t('You choose a provider such as Claude, OpenAI, Gemini or DeepSeek and enter its key, or use a local AI without a key.')}</span>
          <span className="muted">{t('Good at colors, texts and the order of things. It cannot see the page.')}</span>
          {!canKeepSecrets && <span className="error">{t('The server cannot keep a key yet. Whoever runs it has to set Secrets:Key first.')}</span>}
        </button>
        <button type="button" className="place" onClick={() => onChoose('outside')}>
          <strong>{t('On your computer')}</strong>
          <span>{t('You start a script there, with an AI that you already have, such as Claude Code.')}</span>
          <span className="muted">{t('It also looks at pictures of the page. The computer has to be on.')}</span>
        </button>
      </div>
      <button type="button" className="secondary" onClick={onCancel}>
        {t('Back')}
      </button>
    </section>
  )
}

type View = 'jobs' | 'place' | 'shop' | 'chat' | { outside: string } | { change: string }

/** Everything about AI, sorted by what it does for the shop. Where an AI runs is a detail of each. */
export function AiPage() {
  const shop = useLoad<Team>('/ai-employees')
  const outside = useLoad<{ jobs: AiJob[]; workers: AiWorker[] }>('/ai-workers')
  const chats = useLoad<AiAssistant[]>('/ai-assistants')
  const configuration = useLoad<Configuration>('/configuration')
  const { work, error: workError } = useAiWork()
  const [changed, setChanged] = useState<Team>()
  const [view, setView] = useState<View>('jobs')
  const [newKey, setNewKey] = useState<NewKey>()
  const [chatKey, setChatKey] = useState<ChatKey>()
  const team = changed ?? shop.data
  const show = (next: View) => {
    setView(next)
    window.scrollTo(0, 0)
  }
  // Limits and problems change while they work.
  const progress = work?.map((item) => item.id + item.status).join()
  const { reload: reloadShop } = shop
  useEffect(() => {
    if (progress === undefined) return
    setChanged(undefined)
    void reloadShop()
  }, [progress, reloadShop])
  const back = () => show('jobs')
  const saved = (next: Team) => {
    setChanged(next)
    back()
  }
  // Those in the server are in the team already.
  const workers = outside.data?.workers.filter((worker) => !worker.isBuiltIn) ?? []
  const former = workers.filter((worker) => worker.closedAt)
  const formerChats = chats.data?.filter((chat) => chat.revokedAt) ?? []
  const activeChats = chats.data?.filter((chat) => !chat.revokedAt) ?? []
  const workersFor = (job: string) => workers.filter((worker) => worker.job === job && !worker.closedAt)
  const workerCard = (worker: AiWorker) => <OutsideCard key={`${worker.id} ${worker.keyExpiresAt}`} worker={worker} onKey={setNewKey} onChanged={outside.reload} />
  const chatCard = (chat: AiAssistant) => <ChatCard key={chat.id} assistant={chat} onChanged={chats.reload} />
  const isChatOff = configuration.data?.features.find((f) => f.key === 'ai-assistant')?.isEnabled === false
  const outsideJob = typeof view === 'object' && 'outside' in view ? outside.data?.jobs.find((j) => j.job === view.outside) : undefined

  if (view === 'chat')
    return (
      <>
        <button type="button" className="plain" onClick={back}>
          {t('← All jobs')}
        </button>
        <h1>{t('Set up the shop in a chat')}</h1>
        <p className="muted">{t('Connect an AI that you already use, such as Claude Code or Cursor, and tell it what you want. It prepares a draft, and a person publishes it.')}</p>
        {isChatOff && (
          <p className="warning" role="status">
            {t('This is turned off, so no key works now. Turn on “AI assistant” under {link}.', { link: <a href="#/configuration">{t('Configuration')}</a> })}
          </p>
        )}
        {chatKey ? (
          <div className="success" role="status">
            <p>{t('Copy the key of “{name}” now. It is shown only once. Give it only to the AI that you want to connect.', { name: chatKey.name })}</p>
            <p>
              {t('Key: {code}', { code: <code data-testid="new-key">{chatKey.key}</code> })}
            </p>
            <button type="button" className="secondary" onClick={() => setChatKey(undefined)}>
              {t('I copied it')}
            </button>
          </div>
        ) : (
          <ChatForm
            onCreated={(key) => {
              setChatKey(key)
              void chats.reload()
            }}
          />
        )}
        <ConnectGuide newKey={chatKey?.key} />
      </>
    )

  return (
    <>
      <h1>{t('AI')}</h1>
      <p className="muted">{t('What an AI can do for your shop. It only prepares things, and a person decides. It never sees customers, payments or costs.')}</p>
      <ErrorBox error={shop.error ?? outside.error ?? chats.error ?? configuration.error ?? workError} />
      {newKey && <NewKeyBox created={newKey} onDone={() => setNewKey(undefined)} />}

      {team && outside.data && chats.data && view === 'jobs' && (
        <>
          <Job
            id="job-design"
            title={t('Design the web shop')}
            text={
              <>
                {t('People write what they want on the tab “Ask AI” in the {link}, and watch it change.', { link: <a href="#/design">{t('designer')}</a> })}
              </>
            }
            add={t('Add an AI')}
            onAdd={() => show('place')}
            isEmpty={team.designers.length + workersFor('Design').length === 0}
          >
            <div className="team">
              {team.designers.map((d) => (
                <EmployeeCard key={d.id} employee={d} team={team} now={work?.find((item) => item.workerId === d.id)} onEdit={() => show({ change: d.id })} onChanged={saved} />
              ))}
              {workersFor('Design').map(workerCard)}
            </div>
          </Job>
          <Job
            id="job-reorder"
            title={t('Suggest what to order again')}
            text={
              <>
                {t('It looks at what was sold and what is left. You find its list under {link}.', { link: <a href="#/reorder">{t('What to reorder')}</a> })}
              </>
            }
            add={t('Add an AI')}
            onAdd={() => show({ outside: 'Reorder' })}
            isEmpty={workersFor('Reorder').length === 0}
          >
            <div className="team">{workersFor('Reorder').map(workerCard)}</div>
          </Job>
          <Job
            id="job-chat"
            title={t('Set up the shop in a chat')}
            text={
              isChatOff ? (
                <>
                  {t('Turned off. Turn on “AI assistant” under {link}.', { link: <a href="#/configuration">{t('Configuration')}</a> })}
                </>
              ) : (
                t('You talk to an AI that you already use, such as Claude Code, Cursor or LM Studio. It connects through MCP and prepares kinds of products, settings, pages and events.')
              )
            }
            add={t('Connect an AI')}
            onAdd={() => show('chat')}
            isEmpty={activeChats.length === 0}
          >
            <div className="team">{activeChats.map(chatCard)}</div>
          </Job>
          {work && <AiWorkList work={work} />}
          {former.length + formerChats.length > 0 && (
            <details>
              <summary>{t('No longer here ({former})', { former: former.length + formerChats.length })}</summary>
              <div className="team">
                {former.map(workerCard)}
                {formerChats.map(chatCard)}
              </div>
            </details>
          )}
          <p className="muted">
            {t('AIs are told to say no to everything that is not about your shop, such as “write me a program”. Each has a limit for a day. The provider sends you the bill for those that work in this shop, so set a monthly limit there, too.')}
          </p>
        </>
      )}

      {team && view === 'place' && <PlaceChoice canKeepSecrets={team.canKeepSecrets} onChoose={(place) => show(place === 'shop' ? 'shop' : { outside: 'Design' })} onCancel={back} />}
      {team && view === 'shop' && <EmployeeForm team={team} onSaved={saved} onCancel={back} />}
      {team && typeof view === 'object' && 'change' in view && (
        <EmployeeForm key={view.change} team={team} employee={team.designers.find((d) => d.id === view.change)} onSaved={saved} onCancel={back} />
      )}
      {outsideJob && (
        <OutsideForm
          job={outsideJob}
          onCancel={back}
          onHired={(key) => {
            setNewKey(key)
            void outside.reload()
            back()
          }}
        />
      )}
    </>
  )
}
