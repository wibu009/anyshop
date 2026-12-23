import { createDraft } from '../create-draft'
import type { Configuration, DraftSummary, VersionSummary } from '../types'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { usePages } from '../../../shared/hooks/use-pages'
import { formatTime } from '../../../shared/lib/format'
import { ActorName } from '../../../shared/ui/actor-name'
import { ErrorBox } from '../../../shared/ui/error-box'
import { OlderButton } from '../../../shared/ui/older-button'

const sources = { Initial: 'First version', Draft: 'Draft', RollBack: 'Rollback' }

function DraftTable({ isOpen }: { isOpen: boolean }) {
  const drafts = usePages<DraftSummary>(`/configuration/drafts?isOpen=${isOpen}`, (d) => d.id)
  if (drafts.items?.length === 0) return <p>There are none.</p>
  return (
    <>
      <ErrorBox error={drafts.error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Title</th>
              <th>Status</th>
              <th>Last edited by</th>
              <th>Last change</th>
            </tr>
          </thead>
          <tbody>
            {drafts.items?.map((draft) => (
              <tr key={draft.id}>
                <td>
                  <a href={`#/configuration/drafts/${draft.id}`}>{draft.title}</a>
                </td>
                <td>{draft.status === 'Open' ? (draft.isApproved ? 'Approved' : 'Needs approval') : draft.status}</td>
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
      <h1>Configuration</h1>
      <p className="muted">
        Changes start as a draft. You see a preview, approve it and publish it. You can always go back to an earlier version.
      </p>
      <ErrorBox error={configuration.error ?? versions.error} />

      <h2>Features</h2>
      <ul>
        {configuration.data?.features.map((feature) => (
          <li key={feature.key}>
            <strong>{feature.name}</strong>: {feature.isEnabled ? 'on' : 'off'}{' '}
            <button
              type="button"
              className="secondary"
              disabled={busy}
              onClick={() =>
                void run(() =>
                  createDraft(`Turn ${feature.isEnabled ? 'off' : 'on'}: ${feature.name}`, [
                    { section: 'features', key: feature.key, value: { enabled: !feature.isEnabled } },
                  ]),
                )
              }
            >
              Turn {feature.isEnabled ? 'off' : 'on'} {feature.name}
            </button>
            <div className="muted">{feature.description}</div>
          </li>
        ))}
      </ul>
      <ErrorBox error={error} />
      <p>
        <a href="#/product-types">Product types</a> and <a href="#/settings">shop settings</a> have their own pages. A{' '}
        <a href="#/quick-start">quick start</a> sets everything up at once.
      </p>

      <h2>Open drafts</h2>
      <DraftTable isOpen />

      <h2>Published versions</h2>
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Version</th>
              <th>From</th>
              <th>Published by</th>
              <th>Time</th>
            </tr>
          </thead>
          <tbody>
            {versions.items?.map((version, index) => (
              <tr key={version.number}>
                <td>
                  <a href={`#/configuration/versions/${version.number}`}>Version {version.number}</a>
                  {index === 0 && ' (in use)'}
                </td>
                <td>
                  {sources[version.source]}
                  {version.restoredVersion && ` to version ${version.restoredVersion}`}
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

      <h2>Published and discarded drafts</h2>
      <DraftTable isOpen={false} />
    </>
  )
}
