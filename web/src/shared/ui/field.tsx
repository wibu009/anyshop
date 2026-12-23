import type { ReactNode } from 'react'
import { ApiError } from '../api/client'

export function Field({ label, error, children }: { label: string; error?: string; children: ReactNode }) {
  return (
    <label className="field">
      <span>{label}</span>
      {children}
      {error && <small className="field-error">{error}</small>}
    </label>
  )
}

export const fieldError = (error: unknown, field: string) =>
  error instanceof ApiError ? error.fields[field] : undefined
