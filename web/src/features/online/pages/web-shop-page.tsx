import { createDraft } from '../../configuration/create-draft'
import type { Configuration, Setting } from '../../configuration/types'
import type { Product } from '../../catalog/types'
import type { Location } from '../../inventory/types'
import { can, useUser } from '../../account/user-context'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'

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
    [Boolean(value('shop-name')), t('Give the shop a name'), '#/settings', t('Shop settings')],
    [Object.keys(sections.productTypes ?? {}).length > 0, t('Say what you sell'), '#/quick-start', t('Quick start')],
    [Boolean(sections.theme?.theme), t('Choose a look'), '#/design', t('Design')],
    [Boolean(sections.pages?.home), t('Design the start page'), '#/design', t('Design')],
    [Boolean(value('web-delivery') || value('web-pickup')), t('Offer delivery or pick up'), '#/settings', t('Shop settings')],
  ]
  return (
    <>
      <h1>{t('Web shop')}</h1>
      <p>
        <span className="state" data-tone={feature.isEnabled ? 'good' : 'wait'}>
          {feature.isEnabled ? t('Open#state') : t('Closed')}
        </span>{' '}
        {feature.isEnabled ? t('Everyone can look around and order.') : t('Only people with an account see it.')} <a href="/">{t('Look at it')}</a>
      </p>
      <button
        type="button"
        disabled={busy}
        onClick={() =>
          void run(() =>
            createDraft(feature.isEnabled ? t('Close the web shop') : t('Open the web shop'), [
              { section: 'features', key: 'web-shop', value: { enabled: !feature.isEnabled } },
            ]),
          )
        }
      >
        {feature.isEnabled ? t('Close the web shop') : t('Open the web shop')}
      </button>
      <ErrorBox error={error} />

      <h2>{t('Before you open it')}</h2>
      <ul className="checklist">
        {steps.map(([done, text, link, name]) => (
          <li key={text} data-done={done}>
            {text}. <a href={link}>{name}</a>
          </li>
        ))}
        {products.data && (
          <li>
            {products.data.filter((p) => p.isOnline).length}{' '}{t('of {data} products are shown. New products are shown too. Hide one on its own page, from {link}.', { data: products.data.length, link: <a href="#/stock">{t('Stock')}</a> })}
          </li>
        )}
        <li>
          {t('Bank transfers need a bank account. Only the owner can set it on the page {link}.', { link: <a href="#/security">{t('Security')}</a> })}
        </li>
      </ul>

      <h2>{t('Which stock it sells')}</h2>
      <p className="muted">{t('The web shop and the counter of this location share the same goods. An online order holds its goods until they leave.')}</p>
      <div className="options" role="group" aria-label={t('Location that sells online')}>
        {locations.data.filter((l) => !l.isClosed).map((location) => (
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
