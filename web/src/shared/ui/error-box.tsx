import { ApiError } from '../api/client'

export function ErrorBox({ error }: { error: unknown }) {
  if (!error) return null
  const fields = error instanceof ApiError ? [...new Set(Object.values(error.fields))] : []
  return (
    <div className="error" role="alert">
      {fields.length > 1 ? (
        <ul>
          {fields.map((message) => (
            <li key={message}>{message}</li>
          ))}
        </ul>
      ) : error instanceof Error ? (
        error.message
      ) : (
        'Something went wrong.'
      )}
    </div>
  )
}
