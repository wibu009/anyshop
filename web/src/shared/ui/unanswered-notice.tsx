import { t } from '../i18n/t'

export function UnansweredNotice(props: { what: string; onRetry: () => void; onDiscard: () => void }) {
  return (
    <div className="warning" role="status">
      <p>
        {t('The server did not confirm your last {what}, so it may or may not be saved. Send it again: it can only be recorded once.', { what: props.what })}
      </p>
      <button type="button" onClick={props.onRetry}>
        {t('Send again')}
      </button>{' '}
      <button
        type="button"
        className="secondary"
        onClick={() => {
          if (confirm(t('Forget this {what}? First check in the lists whether it was saved.', { what: props.what }))) props.onDiscard()
        }}
      >
        {t('Forget it')}
      </button>
    </div>
  )
}
