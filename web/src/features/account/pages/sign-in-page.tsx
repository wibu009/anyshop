import { useState } from 'react'
import type { User } from '../types'
import { api } from '../../../shared/api/client'
import { useAction } from '../../../shared/hooks/use-action'
import { ErrorBox } from '../../../shared/ui/error-box'
import { Field } from '../../../shared/ui/field'

export function SignInPage({ onSignedIn }: { onSignedIn: (user: User) => void }) {
  const { busy, error, run } = useAction()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  return (
    <main>
      <h1>Sign in to AnyShop</h1>
      <form
        className="card"
        onSubmit={(e) => {
          e.preventDefault()
          void run(async () => onSignedIn(await api.post<User>('/auth/sign-in', { email, password })))
        }}
      >
        <Field label="Email">
          <input type="email" autoComplete="username" value={email} onChange={(e) => setEmail(e.target.value)} required />
        </Field>
        <Field label="Password">
          <input
            type="password"
            autoComplete="current-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            required
          />
        </Field>
        <button disabled={busy}>Sign in</button>
        <ErrorBox error={error} />
      </form>
    </main>
  )
}
