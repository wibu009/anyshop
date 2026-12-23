export function UnansweredNotice(props: { what: string; onRetry: () => void; onDiscard: () => void }) {
  return (
    <div className="warning" role="status">
      <p>
        The server did not confirm your last {props.what}, so it may or may not be saved. Send it again: it can only be
        recorded once.
      </p>
      <button type="button" onClick={props.onRetry}>
        Send again
      </button>{' '}
      <button
        type="button"
        className="secondary"
        onClick={() => {
          if (confirm(`Forget this ${props.what}? First check in the lists whether it was saved.`)) props.onDiscard()
        }}
      >
        Forget it
      </button>
    </div>
  )
}
