import { createDraft } from '../../configuration/create-draft'
import type { Configuration, Setting } from '../../configuration/types'
import type { Product } from '../../catalog/types'
import type { Location } from '../../inventory/types'
import { can, useUser } from '../../account/user-context'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'

/** Where someone looks first to open the web shop: is it open, where are its goods, and what is still missing? */
export function WebShopPage() {
  const user = useUser()
  const configuration = useLoad<Configuration>('/configuration')
  const settings = useLoad<Setting[]>('/configuration/settings')
  const locations = useLoad<Location[]>('/locations')
  const products = useLoad<Product[]>('/products')
  const { busy, error, run } = useAction()
  const feature = configuration.data?.features.find((f) => f.key === 'web-shop')
  if (!feature || !settings.data || !locations.data) return <ErrorBox error={configuration.error ?? settings.error ?? locations.error} />

  const value = (key: string) => settings.data?.find((s) => s.key === key)?.value
  const { sections } = configuration.data!
  const steps: [done: boolean, text: string, link: string, name: string][] = [
    [Boolean(value('shop-name')), 'Give the shop a name', '#/settings', 'Shop settings'],
    [Object.keys(sections.productTypes ?? {}).length > 0, 'Say what you sell', '#/quick-start', 'Quick start'],
    [Boolean(sections.theme?.theme), 'Choose a look', '#/design', 'Design'],
    [Boolean(sections.pages?.home), 'Design the start page', '#/design', 'Design'],
    [Boolean(value('web-delivery') || value('web-pickup')), 'Offer delivery or pick up', '#/settings', 'Shop settings'],
  ]
  return (
    <>
      <h1>Web shop</h1>
      <p>
        <span className="state" data-tone={feature.isEnabled ? 'good' : 'wait'}>
          {feature.isEnabled ? 'Open' : 'Closed'}
        </span>{' '}
        {feature.isEnabled ? 'Everyone can look around and order.' : 'Only people with an account see it.'} <a href="/">Look at it</a>
      </p>
      <button
        type="button"
        disabled={busy}
        onClick={() =>
          void run(() =>
            createDraft(feature.isEnabled ? 'Close the web shop' : 'Open the web shop', [
              { section: 'features', key: 'web-shop', value: { enabled: !feature.isEnabled } },
            ]),
          )
        }
      >
        {feature.isEnabled ? 'Close the web shop' : 'Open the web shop'}
      </button>
      <ErrorBox error={error} />

      <h2>Before you open it</h2>
      <ul className="checklist">
        {steps.map(([done, text, link, name]) => (
          <li key={text} data-done={done}>
            {text}. <a href={link}>{name}</a>
          </li>
        ))}
        {products.data && (
          <li>
            {products.data.filter((p) => p.isOnline).length} of {products.data.length} products are shown. New products are shown too. Hide one on
            its own page, from <a href="#/stock">Stock</a>.
          </li>
        )}
        <li>
          Bank transfers need a bank account. Only the owner can set it on the page <a href="#/security">Security</a>.
        </li>
      </ul>

      <h2>Which stock it sells</h2>
      <p className="muted">The web shop and the counter of this location share the same goods. An online order holds its goods until they leave.</p>
      <div className="options" role="group" aria-label="Location that sells online">
        {locations.data.map((location) => (
          <button
            key={location.id}
            type="button"
            className="secondary"
            aria-pressed={location.sellsOnline}
            disabled={busy || !can(user, 'PublishConfiguration') || user.type !== 'Human'}
            onClick={() =>
              void run(async () => {
                await api.post<void>(`/locations/${location.id}/sell-online`)
                await locations.reload()
              })
            }
          >
            {location.name}
          </button>
        ))}
      </div>
    </>
  )
}
