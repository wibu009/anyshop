import { can, useUser } from '../../account/user-context'
import { useState } from 'react'
import { ProductTypeForm } from '../../catalog/product-type-form'
import { readProductType } from '../../catalog/read-product-type'
import { DifferenceList, ProblemList } from '../difference-list'
import type { Change, Draft, Item } from '../types'
import { api, ApiError } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'

/** Every button sends the revision on the screen, so a decision never counts for content the person did not see. */
export function DraftPage({ id }: { id: string }) {
  const user = useUser()
  const path = `/configuration/drafts/${id}`
  const { data: draft, error, reload } = useLoad<Draft>(path)
  const { busy, error: actionError, run, setError } = useAction()
  const [editing, setEditing] = useState<string>()
  if (!draft) return <ErrorBox error={error} />

  const { revision, title } = draft
  const isOpen = draft.status === 'Open'
  const act = (action: string) =>
    void run(async () => {
      await api.post<Draft>(`${path}/${action}`, { revision })
      await reload()
    })
  const saveChanges = (changes: Change[]) =>
    void run(async () => {
      await api.put<Draft>(path, { revision, title, changes })
      setEditing(undefined)
      await reload()
    })
  const nameOf = (change: Change) => `${change.section}/${change.key}`

  return (
    <>
      <h1>Draft: {title}</h1>
      <dl>
        <dt>Status</dt>
        <dd>
          {draft.status}
          {isOpen && (draft.approval ? ', approved' : ', not approved')}
        </dd>
        <dt>Prepared by</dt>
        <dd>
          <ActorName actor={draft.createdBy} />, {formatTime(draft.createdAt)}
        </dd>
        <dt>Revision</dt>
        <dd>
          {revision}, written by <ActorName actor={draft.updatedBy} />, {formatTime(draft.updatedAt)}
        </dd>
        {draft.approval && (
          <>
            <dt>Approved by</dt>
            <dd>
              <ActorName actor={draft.approval.by} />, {formatTime(draft.approval.at)}
            </dd>
          </>
        )}
      </dl>

      {draft.publishedVersion && (
        <div className="success" role="status">
          Published as <a href={`#/configuration/versions/${draft.publishedVersion}`}>version {draft.publishedVersion}</a>.
        </div>
      )}

      {isOpen && (
        <>
          {draft.isOutdated && (
            <div className="warning" role="status">
              <p>
                Version {draft.currentVersion} was published after this draft was made for version {draft.baseVersion}.
                Update the draft, then check the preview again.
              </p>
              <button type="button" disabled={busy} onClick={() => act('move-to-current')}>
                Update draft
              </button>
            </div>
          )}
          <h2>What publishing changes</h2>
          <ProblemList problems={draft.problems} />
          <DifferenceList key={revision} differences={draft.preview} problems={draft.problems} preview />

          {draft.changes.some((c) => ['theme', 'pages', 'events'].includes(c.section)) && (
            <p>
              <a className="button secondary" href={`#/design/${draft.id}`}>
                See and change it in the designer
              </a>
            </p>
          )}

          <h2>Edit the draft</h2>
          <p className="muted">Any edit cancels an approval.</p>
          <ul>
            {draft.changes.map((change) => (
              <li key={nameOf(change)}>
                <code>{change.key}</code>{' '}
                {change.section === 'productTypes' && change.value && (
                  <button
                    type="button"
                    className="secondary"
                    aria-label={`Edit ${change.key}`}
                    onClick={() => setEditing(nameOf(change))}
                  >
                    Edit
                  </button>
                )}{' '}
                <button
                  type="button"
                  className="secondary"
                  aria-label={`Drop ${change.key} from the draft`}
                  disabled={busy}
                  onClick={() => saveChanges(draft.changes.filter((c) => c !== change))}
                >
                  Drop from draft
                </button>
                {editing === nameOf(change) && (
                  <ProductTypeForm
                    key={revision}
                    initial={readProductType(change.value ?? {})}
                    busy={busy}
                    submitLabel="Save draft"
                    onSubmit={(item) =>
                      saveChanges(draft.changes.map((c) => (c === change ? { ...c, value: item as unknown as Item } : c)))
                    }
                  />
                )}
              </li>
            ))}
          </ul>

          <h2>Decide</h2>
          {!can(user, 'PublishConfiguration') && <p>Someone who may publish the configuration has to approve this draft.</p>}
          <p>
            {!can(user, 'PublishConfiguration') ? null : draft.approval ? (
              <button type="button" disabled={busy} onClick={() => act('publish')}>
                Publish
              </button>
            ) : (
              <button
                type="button"
                disabled={busy || draft.isOutdated || draft.problems.length > 0 || draft.preview.length === 0}
                onClick={() => act('approve')}
              >
                Approve this revision
              </button>
            )}{' '}
            <button type="button" className="secondary" disabled={busy} onClick={() => act('discard')}>
              Discard draft
            </button>
          </p>
        </>
      )}
      <ErrorBox error={actionError ?? error} />
      {actionError instanceof ApiError && actionError.status === 409 && (
        <button
          type="button"
          onClick={() => {
            setError(undefined)
            setEditing(undefined)
            void reload()
          }}
        >
          Reload the draft
        </button>
      )}
    </>
  )
}
