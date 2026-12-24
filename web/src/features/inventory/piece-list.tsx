import { useState } from 'react'
import type { Piece } from './types'
import type { CatalogItem } from '../catalog/use-catalog'
import { api } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { usePages } from '../../shared/hooks/use-pages'
import { formatMoney } from '../../shared/lib/format'
import { ErrorBox } from '../../shared/ui/error-box'
import { MoneyInput } from '../../shared/ui/money-input'
import { OlderButton } from '../../shared/ui/older-button'
import { t } from '../../shared/i18n/t'

const statuses: Record<string, string> = { InStock: t('In stock') }

function PieceRow({ piece: loaded }: { piece: Piece }) {
  const [piece, setPiece] = useState(loaded)
  const [editing, setEditing] = useState(false)
  const [price, setPrice] = useState('')
  const [note, setNote] = useState('')
  const { busy, error, run } = useAction()
  const edit = () => {
    setPrice(piece.price ?? '')
    setNote(piece.note ?? '')
    setEditing(true)
  }
  // Only what changed is sent, so a note never brings an old price back.
  const save = () =>
    run(async () => {
      if (price !== (piece.price ?? '')) setPiece(await api.put<Piece>(`/stock-units/${piece.id}/price`, { price: price || null }))
      if (note !== (piece.note ?? '')) setPiece(await api.put<Piece>(`/stock-units/${piece.id}/note`, { note }))
      setEditing(false)
    })
  return (
    <tr>
      <td>{piece.serial}</td>
      <td>{statuses[piece.status] ?? piece.status}</td>
      <td className="number">{piece.unitCost ? formatMoney(piece.unitCost) : '—'}</td>
      <td className="number">
        {editing ? (
          <MoneyInput aria-label={t('Own price of {serial}', { serial: piece.serial })} value={price} onChange={setPrice} />
        ) : (
          piece.price && formatMoney(piece.price)
        )}
      </td>
      <td>
        {editing ? (
          <input aria-label={t('Note on {serial}', { serial: piece.serial })} value={note} maxLength={500} onChange={(e) => setNote(e.target.value)} />
        ) : (
          piece.note
        )}
        <ErrorBox error={error} />
      </td>
      <td>
        <button
          type="button"
          className="secondary"
          aria-label={`${editing ? t('Save') : t('Edit')} ${piece.serial}`}
          disabled={busy}
          onClick={() => (editing ? void save() : edit())}
        >
          {editing ? t('Save') : t('Edit')}
        </button>
      </td>
    </tr>
  )
}

/** Every piece of a variant that ever had stock. A used piece can have its own price. */
export function PieceList({ item }: { item: CatalogItem }) {
  const pieces = usePages<Piece>(`/stock-units?variantId=${item.id}`, (p) => p.id)
  if (pieces.items?.length === 0) return null
  return (
    <>
      <h3>{t('Pieces of {sku}', { sku: item.sku })}</h3>
      <ErrorBox error={pieces.error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Serial number')}</th>
              <th>{t('Status')}</th>
              <th className="number">{t('Cost')}</th>
              <th className="number">{t('Own price')}</th>
              <th>{t('Note')}</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {pieces.items?.map((piece) => (
              <PieceRow key={piece.id} piece={piece} />
            ))}
          </tbody>
        </table>
      </div>
      <OlderButton list={pieces} />
    </>
  )
}
