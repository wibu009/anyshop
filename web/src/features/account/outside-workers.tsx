import { useState } from 'react'
import { CopyText } from './connect-guide'
import type { AiJob, AiWorker, WorkLimits } from './types'
import { useSensitiveAction } from './use-sensitive-action'
import { api } from '../../shared/api/client'
import { formatTime } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'
import { say } from '../../shared/i18n/say'

export interface NewKey {
  /** What it is for. The browser remembers this, the server does not say it. */
  job: string
  name: string
  key: string
}

const limitNames: Record<keyof WorkLimits, string> = {
  requestsPerHour: t('Requests in an hour'),
  readPerDay: t('Records read in a day'),
  changedPerDay: t('Records changed in a day'),
}

const state = (worker: AiWorker): [text: string, tone: string | undefined] =>
  worker.closedAt ? [t('Closed'), undefined] : worker.lockedAt ? [t('Locked'), 'bad'] : new Date(worker.keyExpiresAt) < new Date() ? [t('Key expired'), 'wait'] : [t('Can work'), 'good']

function LimitFields({ limits, onChange }: { limits: WorkLimits; onChange: (limits: WorkLimits) => void }) {
  return (
    <details>
      <summary>{t('Limits')}</summary>
      <p className="muted">{t('Above a limit, the worker is locked and you get a message. The normal limits fit a shop with a few thousand products.')}</p>
      {(Object.keys(limitNames) as (keyof WorkLimits)[]).map((key) => (
        <Field key={key} label={limitNames[key]}>
          <input type="number" min={1} value={limits[key]} onChange={(e) => onChange({ ...limits, [key]: Number(e.target.value) })} required />
        </Field>
      ))}
    </details>
  )
}

/** An AI that works on a computer of the owner. */
export function OutsideForm({ job, onHired, onCancel }: { job: AiJob; onHired: (key: NewKey) => void; onCancel: () => void }) {
  const [name, setName] = useState('')
  const [daysValid, setDaysValid] = useState('7')
  const [limits, setLimits] = useState<WorkLimits>(job.limits)
  const { busy, error, run, dialog } = useSensitiveAction()
  return (
    <>
      <form
        className="card narrow"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => onHired({ ...(await api.post<NewKey>('/ai-workers', { name, job: job.job, daysValid: Number(daysValid), limits })), job: job.job }))
        }}
      >
        <h2>{t('An AI on your computer')}</h2>
        <p className="muted">
          {t('Its only job: {name}. {description}', { name: say(job.name).toLowerCase(), description: say(job.description) })}
        </p>
        <Field label={t('Name')} error={fieldError(error, 'name')}>
          <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
        </Field>
        <Field label={t('Days until the key expires (1 to 14)')} error={fieldError(error, 'daysValid')}>
          <input type="number" min={1} max={14} value={daysValid} onChange={(e) => setDaysValid(e.target.value)} required />
        </Field>
        <LimitFields limits={limits} onChange={setLimits} />
        <div className="tools">
          <button disabled={busy}>{t('Create its key')}</button>
          <button type="button" className="secondary" onClick={onCancel}>
            {t('Back')}
          </button>
        </div>
        <ErrorBox error={error} />
      </form>
      {/* It has a form of its own. */}
      {dialog}
    </>
  )
}

/** What to do with a new key. It is shown once. */
export function NewKeyBox({ created, onDone }: { created: NewKey; onDone: () => void }) {
  const { origin } = window.location
  const design = `ANYSHOP_WORKER_KEY=${created.key} ANYSHOP_URL=${origin} ANYSHOP_WEB=${origin} ops/design-worker.sh`
  const other = `ANYSHOP_WORKER_KEY=${created.key} ANYSHOP_URL=${origin} claude -p 'Run "ops/work.sh GET /api/work/${created.job.toLowerCase()}" and do the job it describes. Send every request with this script.' --allowedTools "Bash(ops/work.sh:*)"`
  return (
    <div className="success" role="status">
      <p>{t('Copy the key of “{name}” now. It is shown only once. Give it only to the AI that does this job.', { name: created.name })}</p>
      <p>
        {t('Key: {code}', { code: <code data-testid="new-key">{created.key}</code> })}
      </p>
      <p>
        {created.job === 'Design' ? t('Start it on your computer, in a folder with the code of AnyShop. It waits for wishes until you stop it:') : t('Start it on your computer, in a folder with the code of AnyShop, whenever the job should be done:')}
      </p>
      <CopyText text={created.job === 'Design' ? design : other} />
      <button type="button" className="secondary" onClick={onDone}>
        {t('I copied it')}
      </button>
    </div>
  )
}

export function OutsideCard({ worker, onKey, onChanged }: { worker: AiWorker; onKey: (key: NewKey) => void; onChanged: () => Promise<void> }) {
  const { busy, error, run, dialog } = useSensitiveAction()
  const [daysValid, setDaysValid] = useState('7')
  const [limits, setLimits] = useState(worker.limits)
  const [text, tone] = state(worker)
  return (
    <section className="card" aria-label={worker.name}>
      <h3>{worker.name}</h3>
      <p>
        <span className="state" data-tone={tone}>
          {text}
        </span>
      </p>
      {worker.lockedAt && !worker.closedAt && (
        <p className="error">
          {t('It did {lockReason}, {lockedAt}. Find out why before you give it a new key: the old one may be stolen.', { lockReason: say(worker.lockReason ?? ''), lockedAt: formatTime(worker.lockedAt) })}
        </p>
      )}
      <dl>
        <dt>{t('Responsible')}</dt>
        <dd>{worker.responsible}</dd>
        <dt>{t('Works')}</dt>
        <dd>{t('On your computer')}</dd>
        <dt>{t('Key expires')}</dt>
        <dd>{formatTime(worker.keyExpiresAt)}</dd>
        <dt>{t('Last work')}</dt>
        <dd>{worker.lastWorkedAt ? formatTime(worker.lastWorkedAt) : t('Never')}</dd>
        <dt>{t('This hour')}</dt>
        <dd>
          {t('{requestsThisHour} of {requestsPerHour} requests', { requestsThisHour: worker.requestsThisHour, requestsPerHour: worker.limits.requestsPerHour })}
        </dd>
        <dt>{t('Today')}</dt>
        <dd>
          {t('{readToday} of {readPerDay} records read, {changedToday} of {changedPerDay} changed', { readToday: worker.readToday, readPerDay: worker.limits.readPerDay, changedToday: worker.changedToday, changedPerDay: worker.limits.changedPerDay })}
        </dd>
      </dl>
      {!worker.closedAt && (
        <details>
          <summary>{t('New key')}</summary>
          <form
            onSubmit={(e) => {
              e.preventDefault()
              void run(async () => {
                onKey({ ...(await api.post<NewKey>(`/ai-workers/${worker.id}/new-key`, { daysValid: Number(daysValid), limits })), job: worker.job })
                await onChanged()
              })
            }}
          >
            <p className="muted">{t('The old key stops working at once.')}</p>
            <Field label={t('Days until it expires (1 to 14)')} error={fieldError(error, 'daysValid')}>
              <input type="number" min={1} max={14} value={daysValid} onChange={(e) => setDaysValid(e.target.value)} required />
            </Field>
            <LimitFields limits={limits} onChange={setLimits} />
            <button className="secondary" disabled={busy}>
              {t('Make a new key')}
            </button>
          </form>
        </details>
      )}
      {!worker.closedAt && (
        <div className="tools">
        <button
          type="button"
          className="plain"
          disabled={busy}
          aria-label={t('Close {name}', { name: worker.name })}
          onClick={() =>
            confirm(t('Close {name} for good?', { name: worker.name })) &&
            void run(async () => {
              await api.post<void>(`/ai-workers/${worker.id}/close`)
              await onChanged()
            })
          }
        >
          {t('Close')}
        </button>
        </div>
      )}
      <ErrorBox error={error} />
      {dialog}
    </section>
  )
}
