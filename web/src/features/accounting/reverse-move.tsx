import { useState } from 'react'
import { DrawerSelect, useDrawers } from './drawers'
import { api } from '../../shared/api/client'
import { useAction } from '../../shared/hooks/use-action'
import { ErrorBox } from '../../shared/ui/error-box'
import { Field, fieldError } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

/** Takes an entry back with another one. Both stay. */
export function ReverseMove({ path, name, movesCash, onDone }: { path: string; name: string; movesCash: boolean; onDone: () => Promise<void> }) {
  const [isOpen, setIsOpen] = useState(false)
  if (!isOpen)
    return (
      <button type="button" className="plain" aria-label={t('Reverse {text}', { text: name })} onClick={() => setIsOpen(true)}>
        {t('Reverse')}
      </button>
    )
  return <ReverseForm path={path} movesCash={movesCash} onDone={onDone} onClose={() => setIsOpen(false)} />
}

function ReverseForm({ path, movesCash, onDone, onClose }: { path: string; movesCash: boolean; onDone: () => Promise<void>; onClose: () => void }) {
  const [reason, setReason] = useState('')
  const [drawer, setDrawer] = useState('')
  const [id] = useState(() => crypto.randomUUID())
  const { busy, error, run } = useAction()
  return (
    <form
      className="reverse"
      onSubmit={(e) => {
        e.preventDefault()
        void run(async () => {
          await api.post<void>(path, { id, reason, ...(drawer && { cashShiftId: drawer }) })
          await onDone()
          onClose()
        })
      }}
    >
      <Field label={t('What was wrong?')} error={fieldError(error, 'reason')}>
        <input value={reason} onChange={(e) => setReason(e.target.value)} required maxLength={200} autoFocus />
      </Field>
      {movesCash && <ReverseDrawer value={drawer} onChange={setDrawer} error={fieldError(error, 'cashShiftId')} />}
      <button disabled={busy}>{t('Reverse it')}</button>{' '}
      <button type="button" className="secondary" onClick={onClose}>
        {t('Cancel')}
      </button>
      <ErrorBox error={error} />
    </form>
  )
}

function ReverseDrawer(props: { value: string; onChange: (id: string) => void; error?: string }) {
  return <DrawerSelect drawers={useDrawers()} {...props} />
}
