import { useState } from 'react'
import type { Count, CountLine } from '../types'
import { useCatalog } from '../../catalog/use-catalog'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatNumber, formatTime } from '../../../shared/lib/format'
import { splitValues } from '../../../shared/lib/lines'
import { ErrorBox } from '../../../shared/ui/error-box'

const saved = (line: CountLine) => (line.countedSerials?.length === 0 ? '0' : line.countedSerials?.join('\n')) ?? line.counted ?? ''

export function CountPage({ id }: { id: string }) {
  const count = useLoad<Count>(`/stock-counts/${id}`)
  const catalog = useCatalog()
  const { busy, error, run } = useAction()
  const [entered, setEntered] = useState<Record<string, string>>({})
  if (!count.data) return <ErrorBox error={count.error} />

  const isOpen = count.data.status === 'Open'
  const { lines } = count.data
  const save = async () => {
    const changed = lines.filter((l) => entered[l.variantId] !== undefined && entered[l.variantId] !== saved(l))
    if (changed.length > 0) {
      await api.put<Count>(`/stock-counts/${id}/lines`, {
        lines: changed.map(({ variantId, expectedSerials }) => {
          // An empty field means that nobody counted it. No piece at all is written as 0.
          const text = entered[variantId]!.trim()
          if (!text) return { variantId }
          return expectedSerials ? { variantId, serials: text === '0' ? [] : splitValues(text) } : { variantId, counted: text }
        }),
      })
    }
  }
  const act = (action?: 'post' | 'cancel') =>
    void run(async () => {
      if (action !== 'cancel') await save()
      if (action) await api.post<Count>(`/stock-counts/${id}/${action}`)
      await count.reload()
      setEntered({})
    })

  return (
    <>
      <h1>Stock count</h1>
      <p>
        {count.data.status}, started {formatTime(count.data.startedAt)}.
        {isOpen && ' Enter what is on the shelf. Leave a product empty if nobody counted it: then it stays as it is.'}
      </p>
      <ErrorBox error={catalog.error ?? count.error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>Product</th>
              <th>SKU</th>
              <th className="number">Expected at the start</th>
              <th>Counted</th>
              {!isOpen && <th className="number">Corrected by</th>}
            </tr>
          </thead>
          <tbody>
            {lines.map((line) => {
              const item = catalog.find(line.variantId)
              const field = {
                'aria-label': `Counted ${item?.name}`,
                value: entered[line.variantId] ?? saved(line),
                onChange: (e: { target: { value: string } }) => setEntered((all) => ({ ...all, [line.variantId]: e.target.value })),
              }
              return (
                <tr key={line.variantId}>
                  <td>{item?.name}</td>
                  <td>{item?.sku}</td>
                  <td className="number">
                    {formatNumber(line.expected)}
                    {line.expectedSerials && <div className="muted">{line.expectedSerials.join(', ')}</div>}
                  </td>
                  <td>
                    {!isOpen ? (
                      (line.countedSerials?.join(', ') ?? (line.counted ? formatNumber(line.counted) : 'Not counted'))
                    ) : line.expectedSerials ? (
                      <textarea rows={3} placeholder="Serial numbers, or 0 for none" {...field} />
                    ) : (
                      <input inputMode="numeric" {...field} />
                    )}
                  </td>
                  {!isOpen && <td className="number">{line.difference && formatNumber(line.difference)}</td>}
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>
      {isOpen && (
        <p>
          <button type="button" className="secondary" disabled={busy} onClick={() => act()}>
            Save for later
          </button>{' '}
          <button type="button" disabled={busy} onClick={() => act('post')}>
            Finish and correct stock
          </button>{' '}
          <button type="button" className="secondary" disabled={busy} onClick={() => act('cancel')}>
            Cancel count
          </button>
        </p>
      )}
      <ErrorBox error={error} />
    </>
  )
}
