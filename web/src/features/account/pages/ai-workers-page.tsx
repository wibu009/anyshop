import { useState } from 'react'
import type { AiJob, AiWorker, WorkLimits } from '../types'
import { useSensitiveAction } from '../use-sensitive-action'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatTime } from '../../../shared/lib/format'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field, fieldError } from '../../../shared/ui/field'

interface NewKey {
  name: string
  key: string
}

const limitNames: Record<keyof WorkLimits, string> = {
  requestsPerHour: 'Requests in an hour',
  readPerDay: 'Records read in a day',
  changedPerDay: 'Records changed in a day',
}

const state = (worker: AiWorker): [text: string, tone: string | undefined] =>
  worker.closedAt ? ['Closed', undefined] : worker.lockedAt ? ['Locked', 'bad'] : new Date(worker.keyExpiresAt) < new Date() ? ['Key expired', 'wait'] : ['Can work', 'good']

function HireForm({ jobs, onCreate, busy, error }: { jobs: AiJob[]; onCreate: (body: object) => void; busy: boolean; error: unknown }) {
  const [name, setName] = useState('')
  const [jobKey, setJobKey] = useState(jobs[0]?.job ?? '')
  const [daysValid, setDaysValid] = useState('7')
  const job = jobs.find((j) => j.job === jobKey)
  const [limits, setLimits] = useState<WorkLimits | undefined>(job?.limits)
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        onCreate({ name, job: jobKey, daysValid: Number(daysValid), limits })
      }}
    >
      <h3>New worker</h3>
      <Field label="Name" error={fieldError(error, 'name')}>
        <input value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
      </Field>
      <Field label="Its only job" error={fieldError(error, 'job')}>
        <select
          value={jobKey}
          onChange={(e) => {
            setJobKey(e.target.value)
            setLimits(jobs.find((j) => j.job === e.target.value)?.limits)
          }}
        >
          {jobs.map((j) => (
            <option key={j.job} value={j.job}>
              {j.name}
            </option>
          ))}
        </select>
        <small className="muted">{job?.description}</small>
      </Field>
      <Field label="Days until the key expires (1 to 14)" error={fieldError(error, 'daysValid')}>
        <input type="number" min={1} max={14} value={daysValid} onChange={(e) => setDaysValid(e.target.value)} required />
      </Field>
      {limits && (
        <details>
          <summary>Limits</summary>
          <p className="muted">Above a limit, the worker is locked and you get a message. The normal limits fit a shop with a few thousand products.</p>
          {(Object.keys(limitNames) as (keyof WorkLimits)[]).map((key) => (
            <Field key={key} label={limitNames[key]}>
              <input type="number" min={1} value={limits[key]} onChange={(e) => setLimits({ ...limits, [key]: Number(e.target.value) })} required />
            </Field>
          ))}
        </details>
      )}
      <button disabled={busy}>Create worker</button>
      <ErrorBox error={error} />
    </form>
  )
}

export function AiWorkersPage() {
  const { data, error: loadError, reload } = useLoad<{ jobs: AiJob[]; workers: AiWorker[] }>('/ai-workers')
  const { busy, error, run, dialog } = useSensitiveAction()
  const [created, setCreated] = useState<NewKey>()
  const showKey = (path: string, body: object) =>
    void run(async () => {
      setCreated(undefined)
      setCreated(await api.post<NewKey>(path, body))
      await reload()
    })
  return (
    <>
      <h1>AI workers</h1>
      <p className="muted">
        An AI worker does one job by itself, for example every night. You are responsible for it. It sees only what the job needs, and a person decides
        about everything it suggests.
      </p>
      <ErrorBox error={loadError} />
      {created && (
        <div className="success" role="status">
          <p>Copy the key of “{created.name}” now. It is shown only once. Give it only to the AI that does this job.</p>
          <p>
            Key: <code data-testid="new-key">{created.key}</code>
          </p>
          <p>
            Tell the AI to read <code>{window.location.origin}/api/work/reorder</code> with the header <code>Authorization: Bearer &lt;key&gt;</code>. It finds its
            instructions there.
          </p>
          <button type="button" className="secondary" onClick={() => setCreated(undefined)}>
            I copied it
          </button>
        </div>
      )}
      {data && <HireForm key={data.workers.length} jobs={data.jobs} busy={busy} error={error} onCreate={(body) => showKey('/ai-workers', body)} />}
      {dialog}

      <h2>Workers</h2>
      {data?.workers.length === 0 && <p>There are none yet.</p>}
      <div className="columns">
        {data?.workers.map((worker) => {
          const [text, tone] = state(worker)
          return (
            <section className="card" key={worker.id} aria-label={worker.name}>
              <h3>{worker.name}</h3>
              <p>
                <span className="state" data-tone={tone}>
                  {text}
                </span>{' '}
                {data.jobs.find((j) => j.job === worker.job)?.name}
              </p>
              {worker.lockedAt && !worker.closedAt && (
                <p className="error">
                  It did {worker.lockReason}, {formatTime(worker.lockedAt)}. Find out why before you give it a new key: the old one may be stolen.
                </p>
              )}
              <dl>
                <dt>Responsible</dt>
                <dd>{worker.responsible}</dd>
                <dt>Key expires</dt>
                <dd>{formatTime(worker.keyExpiresAt)}</dd>
                <dt>Last work</dt>
                <dd>{worker.lastWorkedAt ? formatTime(worker.lastWorkedAt) : 'Never'}</dd>
                <dt>This hour</dt>
                <dd>
                  {worker.requestsThisHour} of {worker.limits.requestsPerHour} requests
                </dd>
                <dt>Today</dt>
                <dd>
                  {worker.readToday} of {worker.limits.readPerDay} records read, {worker.changedToday} of {worker.limits.changedPerDay} changed
                </dd>
              </dl>
              {!worker.closedAt && (
                <p>
                  <button type="button" className="secondary" disabled={busy} aria-label={`New key for ${worker.name}`} onClick={() => showKey(`/ai-workers/${worker.id}/new-key`, { daysValid: 7 })}>
                    New key for 7 days
                  </button>{' '}
                  <button
                    type="button"
                    className="plain"
                    disabled={busy}
                    aria-label={`Close ${worker.name}`}
                    onClick={() =>
                      confirm(`Close ${worker.name} for good?`) &&
                      void run(async () => {
                        await api.post<void>(`/ai-workers/${worker.id}/close`)
                        await reload()
                      })
                    }
                  >
                    Close
                  </button>
                </p>
              )}
            </section>
          )
        })}
      </div>
    </>
  )
}
