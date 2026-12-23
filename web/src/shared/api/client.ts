/** The server answered and said no. */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly code: string,
    message: string,
    readonly fields: Record<string, string>,
  ) {
    super(message)
  }
}

/** No usable answer arrived, so the request may or may not have been saved. */
export class NoAnswerError extends Error {
  constructor() {
    super('The server did not answer. Check that it is running and try again.')
  }
}

/** Fired when the server no longer accepts the session. */
export const signedOutEvent = 'anyshop:signed-out'

/** Fired when an answer shows that this tab has an old picture of the account, for example without a new passkey. */
export const accountChangedEvent = 'anyshop:account-changed'

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  let response: Response
  let data: unknown
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    })
    const text = await response.text()
    data = text ? JSON.parse(text) : undefined
  } catch {
    throw new NoAnswerError()
  }
  if (response.ok) return data as T

  if (response.status === 401) {
    window.dispatchEvent(new Event(signedOutEvent))
    throw new ApiError(401, 'signed_out', 'Your session has ended. Sign in again.', {})
  }

  const problem = data as { title?: string; code?: string; errors?: Record<string, string> } | undefined
  if (!problem?.title) throw new NoAnswerError()
  if (problem.code === 'passkey_needed' || problem.code === 'passkey_missing') window.dispatchEvent(new Event(accountChangedEvent))
  throw new ApiError(response.status, problem.code ?? 'unknown', problem.title, problem.errors ?? {})
}

export const api = {
  get: <T>(path: string) => request<T>('GET', path),
  post: <T>(path: string, body?: unknown) => request<T>('POST', path, body),
  put: <T>(path: string, body: unknown) => request<T>('PUT', path, body),
  delete: <T>(path: string) => request<T>('DELETE', path),
}
