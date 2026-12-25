import { DifferenceList, ProblemList } from '../difference-list'
import type { Version } from '../types'
import { useSensitiveAction } from '../../account/use-sensitive-action'
import { api } from '../../../shared/api/client'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'

export function VersionPage({ number }: { number: string }) {
  const { data: version, error } = useLoad<Version>(`/configuration/versions/${number}`)
  const { busy, error: actionError, run, dialog } = useSensitiveAction()
  if (!version) return <ErrorBox error={error} />

  const { currentVersion } = version
  const isCurrent = version.number === currentVersion
  return (
    <>
      <h1>{t('Version {number}', { number: version.number })}</h1>
      <p>
        {t('{part}Published by', { part: isCurrent ? t('In use now.') + ' ' : t('Version {currentVersion} is in use now.', { currentVersion }) + ' ' })}{' '}<ActorName actor={version.publishedBy} />, {formatTime(version.publishedAt)}.{' '}
        {version.restoredVersion && t('Rolled back to version {restoredVersion}.', { restoredVersion: version.restoredVersion }) + ' '}
        {version.draftId && <a href={`#/configuration/drafts/${version.draftId}`}>{t('See the draft')}</a>}
      </p>
      <h2>{t('What it changed')}</h2>
      <DifferenceList differences={version.changes} />
      {!isCurrent && (
        <>
          <h2>{t('Roll back to this version')}</h2>
          <p className="muted">
            {t('Rolling back publishes this content again as a new version. Orders, payments and stock never change.')}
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
              {t('Roll back to version {number}', { number: version.number })}
            </button>
          </p>
          <ErrorBox error={actionError} />
          {dialog}
        </>
      )}
    </>
  )
}
