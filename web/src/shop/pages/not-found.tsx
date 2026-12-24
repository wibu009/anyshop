import { Link } from '../router'
import { useTitle } from '../use-title'
import { t } from '../../shared/i18n/t'

export function NotFound({ what = 'page' }: { what?: string }) {
  useTitle(t('Not found'))
  return (
    <div className="inner simple">
      <h1>{t('We cannot find this {what}', { what })}</h1>
      <p>{t('It may have moved, or it is not for sale any more.')}</p>
      <Link className="button" href="/products">
        {t('See all products')}
      </Link>
    </div>
  )
}
