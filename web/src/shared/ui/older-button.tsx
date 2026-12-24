import { t } from '../i18n/t'

export function OlderButton(props: { list: { hasOlder: boolean; busy: boolean; loadOlder: () => Promise<void> } }) {
  const { hasOlder, busy, loadOlder } = props.list
  if (!hasOlder) return null
  return (
    <p>
      <button type="button" className="secondary" disabled={busy} onClick={() => void loadOlder()}>
        {t('Show older')}
      </button>
    </p>
  )
}
