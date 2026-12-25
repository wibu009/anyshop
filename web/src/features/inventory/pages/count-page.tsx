import { formatQuantity, readQuantity, writeQuantity } from '../../../shared/lib/units'
import { useRef, useState } from 'react'
import type { Count, CountLine } from '../types'
import { useCatalog } from '../../catalog/use-catalog'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { useLoad } from '../../../shared/hooks/use-load'
import { formatTime } from '../../../shared/lib/format'
import { splitValues } from '../../../shared/lib/lines'
import { ErrorBox } from '../../../shared/ui/error-box'
import { t } from '../../../shared/i18n/t'
import { say } from '../../../shared/i18n/say'

const saved = (line: CountLine) => (line.countedSerials?.length === 0 ? '0' : line.countedSerials?.join('\n')) ?? writeQuantity(line.counted ?? '')

export function CountPage({ id }: { id: string }) {
  const count = useLoad<Count>(`/stock-counts/${id}`)
  const catalog = useCatalog()
  const { busy, error, run } = useAction()
  const [entered, setEntered] = useState<Record<string, string>>({})
  /** The text of each product that the server has. */
  const [sent, setSent] = useState<Record<string, string>>({})
  const [saveError, setSaveError] = useState<unknown>()
  const saving = useRef({ last: Promise.resolve(), failed: new Set<string>() })
  if (!count.data) return <ErrorBox error={count.error} />

  const isOpen = count.data.status === 'Open'
  const { lines } = count.data
  const isUnsaved = (line: CountLine) => {
    const text = entered[line.variantId]
    return text !== undefined && text.trim() !== (sent[line.variantId] ?? saved(line))
  }

  // Saved at once, because the server has to know which sales happened before this number and which come later.
  const save = (line: CountLine) => {
    if (!isUnsaved(line)) return
    const { variantId, expectedSerials } = line
    const text = entered[variantId]!.trim()
    // An empty field means that nobody counted it. No piece at all is written as 0.
    const value = !text ? {} : expectedSerials ? { serials: text === '0' ? [] : splitValues(text) } : { counted: readQuantity(text) }
    const queue = saving.current
    queue.last = queue.last.then(async () => {
      try {
        await api.put<Count>(`/stock-counts/${id}/lines`, { lines: [{ variantId, ...value }] })
        setSent((all) => ({ ...all, [variantId]: text }))
        setSaveError(undefined)
        queue.failed.delete(variantId)
      } catch (e) {
        setSaveError(e)
        queue.failed.add(variantId)
      }
    })
  }
  const act = (action: 'post' | 'cancel') =>
    void run(async () => {
      await saving.current.last
      if (action === 'post' && saving.current.failed.size > 0) {
        throw new Error(t('Some numbers are not saved. Count those products again, then finish.'))
      }
      await api.post<Count>(`/stock-counts/${id}/${action}`)
      await count.reload()
    })

  return (
    <>
      <h1>{t('Stock count')}</h1>
      <p>
        {t('{status}, started {startedAt}.{isOpen}', { status: say(count.data.status), startedAt: formatTime(count.data.startedAt), isOpen: isOpen &&
          ' ' + t('Go from shelf to shelf and enter what is there right now. Every number is saved when you leave its field, so the shop can go on selling. Leave a product empty if nobody counted it: then it stays as it is.') })}
      </p>
      <ErrorBox error={catalog.error ?? count.error} />
      <div className="table">
        <table>
          <thead>
            <tr>
              <th>{t('Product')}</th>
              <th>{t('SKU')}</th>
              <th className="number">{t('Expected at the start')}</th>
              <th>{t('Counted')}</th>
              {!isOpen && <th className="number">{t('Corrected by')}</th>}
            </tr>
          </thead>
          <tbody>
            {lines.map((line) => {
              const item = catalog.find(line.variantId)
              const field = {
                'aria-label': t('Counted {name}', { name: item?.name }),
                value: entered[line.variantId] ?? saved(line),
                onChange: (e: { target: { value: string } }) => setEntered((all) => ({ ...all, [line.variantId]: e.target.value })),
                onBlur: () => save(line),
              }
              return (
                <tr key={line.variantId}>
                  <td>{item?.name}</td>
                  <td>{item?.sku}</td>
                  <td className="number">
                    {formatQuantity(line.expected)}
                    {line.expectedSerials && <div className="muted">{line.expectedSerials.join(', ')}</div>}
                  </td>
                  <td>
                    {!isOpen ? (
                      (line.countedSerials?.join(', ') ?? (line.counted ? formatQuantity(line.counted) : t('Not counted')))
                    ) : line.expectedSerials ? (
                      <textarea rows={3} placeholder={t('Serial numbers, or 0 for none')} {...field} />
                    ) : (
                      <input inputMode="decimal" {...field} />
                    )}
                    {isOpen && field.value.trim() !== '' && (
                      <div className="muted">{isUnsaved(line) ? t('Not saved yet') : t('Saved')}</div>
                    )}
                  </td>
                  {!isOpen && <td className="number">{line.difference && formatQuantity(line.difference)}</td>}
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>
      {isOpen && (
        <p>
          <button type="button" disabled={busy} onClick={() => act('post')}>
            {t('Finish and correct stock')}
          </button>{' '}
          <button type="button" className="secondary" disabled={busy} onClick={() => act('cancel')}>
            {t('Cancel count')}
          </button>
        </p>
      )}
      <ErrorBox error={saveError ?? error} />
    </>
  )
}
