import { Link } from '../router'
import { useTitle } from '../use-title'

export function NotFound({ what = 'page' }: { what?: string }) {
  useTitle('Not found')
  return (
    <div className="inner simple">
      <h1>We cannot find this {what}</h1>
      <p>It may have moved, or it is not for sale any more.</p>
      <Link className="button" href="/products">
        See all products
      </Link>
    </div>
  )
}
