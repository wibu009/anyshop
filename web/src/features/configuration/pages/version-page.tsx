import { DifferenceList, ProblemList } from '../difference-list'
import type { Version } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'

export function VersionPage({ number }: { number: string }) {
  const { data: version, error } = useLoad<Version>(`/configuration/versions/${number}`)
  const { busy, error: actionError, run } = useAction()
  if (!version) return <ErrorBox error={error} />

  const { currentVersion } = version
  const isCurrent = version.number === currentVersion
  return (
    <>
      <h1>Version {version.number}</h1>
      <p>
        {isCurrent ? 'In use now. ' : `Version ${currentVersion} is in use now. `}
        Published by <ActorName actor={version.publishedBy} />, {formatTime(version.publishedAt)}.{' '}
        {version.restoredVersion && `Rolled back to version ${version.restoredVersion}. `}
        {version.draftId && <a href={`#/configuration/drafts/${version.draftId}`}>See the draft</a>}
      </p>
      <h2>What it changed</h2>
      <DifferenceList differences={version.changes} />
      {!isCurrent && (
        <>
          <h2>Roll back to this version</h2>
          <p className="muted">
            Rolling back publishes this content again as a new version. Orders, payments and stock never change.
          </p>
          <ProblemList problems={version.rollBackProblems} />
          <DifferenceList differences={version.rollBackPreview} />
          <p>
            <button
              type="button"
              disabled={busy || version.rollBackProblems.length > 0 || version.rollBackPreview.length === 0}
              onClick={() =>
                void run(async () => {
                  const published = await api.post<Version>(`/configuration/versions/${number}/roll-back`, { currentVersion })
                  window.location.hash = `#/configuration/versions/${published.number}`
                })
              }
            >
              Roll back to version {version.number}
            </button>
          </p>
          <ErrorBox error={actionError} />
        </>
      )}
    </>
  )
}
