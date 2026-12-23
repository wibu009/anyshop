import { useState } from 'react'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { ErrorBox } from '../../../shared/ui/error-box'

/**
 * The link in a message to the owner leads here. It works without signing in. It asks first, because mail programs
 * open links to check them.
 */
export function CancelChangePage({ token }: { token: string }) {
  const { busy, error, run } = useAction()
  const [isDone, setIsDone] = useState(false)
  return (
    <main className="alone">
      <h1>Cancel a security change</h1>
      {isDone ? (
        <div className="success" role="status">
          <p>The change is cancelled, and the account that asked for it was signed out everywhere.</p>
          <p>
            Someone could use that account. <a href="#/account">Sign in</a>, choose a new password and remove passkeys that
            are not yours.
          </p>
        </div>
      ) : (
        <div className="card">
          <p>If you did not ask for the change in the message, cancel it now. Nothing else in the shop changes.</p>
          <button
            type="button"
            disabled={busy}
            onClick={() =>
              void run(async () => {
                await api.post<void>('/security/cancel-by-link', { token })
                setIsDone(true)
              })
            }
          >
            Cancel the change
          </button>
          <ErrorBox error={error} />
        </div>
      )}
    </main>
  )
}
