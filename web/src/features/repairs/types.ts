import type { Actor, Decimal } from '../../shared/api/types'
import type { Unit } from '../../shared/lib/units'
import { t } from '../../shared/i18n/t'

export type RepairStatus = 'Received' | 'Working' | 'WaitingForParts' | 'WaitingForCustomer' | 'Declined' | 'Ready' | 'HandedOver' | 'GivenBack'

export interface RepairSummary {
  id: string
  number: string
  locationId: string
  customer: string
  /** Only the last digits for people who may not see contact details. */
  phone: string
  item: string
  serial: string | null
  status: RepairStatus
  isUnderWarranty: boolean
  estimate: Decimal | null
  promisedOn: string | null
  isLate: boolean
  createdAt: string
}

export interface Repair {
  summary: RepairSummary
  fault: string
  accessories: string | null
  /** The sale of it, if the shop sold it. */
  orderId: string | null
  orderNumber: string | null
  /** The sale that paid for the repair. */
  saleId: string | null
  saleNumber: string | null
  closedAt: string | null
  isMasked: boolean
  isRemoved: boolean
  actor: Actor
  steps: { id: string; status: RepairStatus; note: string | null; estimate: Decimal | null; at: string; actor: Actor }[]
  parts: { id: string; variantId: string; name: string; serial: string | null; quantity: Decimal; unit: Unit }[]
}

/** Something that a customer bought here. */
export interface SoldThing {
  orderLineId: string
  orderId: string
  orderNumber: string
  productName: string
  options: string
  serial: string | null
  quantity: Decimal
  unit: Unit
  soldAt: string
  /** The last day of the warranty. */
  until: string | null
  isUnderWarranty: boolean
  hasComeBack: boolean
  repairNumber: string | null
}

export const statusNames: Record<RepairStatus, string> = {
  Received: t('Taken in'),
  Working: t('Being repaired'),
  WaitingForParts: t('Waiting for parts'),
  WaitingForCustomer: t('Waiting for the customer'),
  Declined: t('The customer does not want it'),
  Ready: t('Ready'),
  HandedOver: t('Handed over'),
  GivenBack: t('Given back without a repair'),
}

export const tones: Partial<Record<RepairStatus, string>> = { Ready: 'good', HandedOver: 'good', WaitingForParts: 'wait', WaitingForCustomer: 'wait', Declined: 'bad' }
