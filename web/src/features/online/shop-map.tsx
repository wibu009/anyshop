import { useLoad } from '../../shared/hooks/use-load'
import { DeliveryMapView, type MapProps } from '../../shared/ui/delivery-map'
import { ErrorBox } from '../../shared/ui/error-box'

/** A map on a page of the shop, with the pictures from its settings. */
export function ShopMap(props: Omit<MapProps, 'tiles'>) {
  const { data, error } = useLoad<{ tiles: string }>('/map')
  return data ? <DeliveryMapView {...props} tiles={data.tiles} /> : <ErrorBox error={error} />
}
