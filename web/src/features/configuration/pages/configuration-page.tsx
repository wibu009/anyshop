import { createDraft } from '../create-draft'
import type { Configuration, DraftSummary, VersionSummary } from '../types'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { usePages } from '../../../shared/hooks/use-pages'
import { formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { OlderButton } from '../../../shared/ui/older-button'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

const sources = { Initial: t('First version'), Draft: t('Draft'), RollBack: t('Rollback') }

function DraftTable({ isOpen }: { isOpen: boolean }) {
  const drafts = usePages<DraftSummary>(`/configuration/drafts?isOpen=${isOpen}`, (d) => d.id)
  if (drafts.items?.length === 0) return <p>{t('There are none.')}</p>
  return (
    <>
      <ErrorBox error={drafts.error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Title')}</th>
              <th>{t('Status')}</th>
              <th>{t('Last edited by')}</th>
              <th>{t('Last change')}</th>
            </tr>
          </thead>
          <tbody>
            {drafts.items?.map((draft) => (
              <tr key={draft.id}>
                <td>
                  <a href={`#/configuration/drafts/${draft.id}`}>{say(draft.title)}</a>
                </td>
                <td>{draft.status === 'Open' ? (draft.isApproved ? t('Approved') : t('Needs approval')) : say(draft.status)}</td>
                <td>
                  <ActorName actor={draft.updatedBy} />
                </td>
                <td>{formatTime(draft.updatedAt)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <OlderButton list={drafts} />
    </>
  )
}

export function ConfigurationPage() {
  const configuration = useLoad<Configuration>('/configuration')
  const versions = usePages<VersionSummary>('/configuration/versions', (v) => v.number)
  const { busy, error, run } = useAction()

  return (
    <>
      <h1>{t('Configuration')}</h1>
      <p className="muted">
        {t('Changes start as a draft. You see a preview, approve it and publish it. You can always go back to an earlier version.')}
      </p>
      <ErrorBox error={configuration.error ?? versions.error} />

      <h2>{t('Features')}</h2>
      <ul>
        {configuration.data?.features.map((feature) => (
          <li key={feature.key}>
            <strong>{say(feature.name)}</strong>: {feature.isEnabled ? t('on') : t('off')}{' '}
            <button
              type="button"
              className="secondary"
              disabled={busy}
              onClick={() =>
                void run(() =>
                  createDraft(t('{part}: {name}', { part: feature.isEnabled ? t('Turn off') : t('Turn on'), name: say(feature.name) }), [
                    { section: 'features', key: feature.key, value: { enabled: !feature.isEnabled } },
                  ]),
                )
              }
            >
              {t('{part} {name}', { part: feature.isEnabled ? t('Turn off') : t('Turn on'), name: say(feature.name) })}
            </button>
            <div className="muted">{say(feature.description)}</div>
          </li>
        ))}
      </ul>
      <ErrorBox error={error} />
      <p>
        {t('{link} and {link2} have their own pages. A {link3} sets everything up at once.', { link: <a href="#/product-types">{t('Product types')}</a>, link2: <a href="#/settings">{t('shop settings')}</a>, link3: <a href="#/quick-start">{t('quick start')}</a> })}
      </p>

      <h2>{t('Open drafts')}</h2>
      <DraftTable isOpen />

      <h2>{t('Published versions')}</h2>
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Version')}</th>
              <th>{t('From')}</th>
              <th>{t('Published by')}</th>
              <th>{t('Time')}</th>
            </tr>
          </thead>
          <tbody>
            {versions.items?.map((version, index) => (
              <tr key={version.number}>
                <td>
                  <a href={`#/configuration/versions/${version.number}`}>{t('Version {number}', { number: version.number })}</a>
                  {index === 0 && ' ' + t('(in use)')}
                </td>
                <td>
                  {sources[version.source]}
                  {version.restoredVersion && ' ' + t('to version {restoredVersion}', { restoredVersion: version.restoredVersion })}
                </td>
                <td>
                  <ActorName actor={version.publishedBy} />
                </td>
                <td>{formatTime(version.publishedAt)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <OlderButton list={versions} />

      <h2>{t('Published and discarded drafts')}</h2>
      <DraftTable isOpen={false} />
    </>
  )
}
