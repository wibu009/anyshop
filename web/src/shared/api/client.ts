import { t } from '../i18n/t'
import { say } from '../i18n/say'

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
    super(t('The server did not answer. Check that it is running and try again.'))
  }
}

/** Fired when the server no longer accepts the session. */
export const signedOutEvent = 'anyshop:signed-out'

/** Fired when an answer shows that this tab has an old picture of the account, for example without a new passkey. */
export const accountChangedEvent = 'anyshop:account-changed'

/** Fired when a request got no answer. The page then checks whether the server is still there. */
export const noAnswerEvent = 'anyshop:no-answer'

/** When a line is dead but the network looks fine, a browser would wait for minutes. */
const patience = 30_000

/** Pages look for news by themselves. After some minutes without a click, that must not keep somebody signed in. */
let lastInput = Date.now()
for (const sign of ['pointerdown', 'keydown']) window.addEventListener(sign, () => (lastInput = Date.now()), { capture: true, passive: true })
const isIdle = () => Date.now() - lastInput > 5 * 60_000

async function request<T>(method: string, path: string, body?: unknown, timeout = patience, asFile = false): Promise<T> {
  let response: Response
  let data: unknown
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: { ...(body !== undefined && { 'Content-Type': 'application/json' }), ...(isIdle() && { 'X-Idle': '1' }) },
      body: body === undefined ? undefined : JSON.stringify(body),
      signal: AbortSignal.timeout(timeout),
    })
    if (asFile && response.ok) return (await response.blob()) as T
    const text = await response.text()
    data = text ? JSON.parse(text) : undefined
  } catch {
    window.dispatchEvent(new Event(noAnswerEvent))
    throw new NoAnswerError()
  }
  if (response.ok) return data as T

  if (response.status === 401) {
    window.dispatchEvent(new Event(signedOutEvent))
    throw new ApiError(401, 'signed_out', t('Your session has ended. Sign in again.'), {})
  }

  const problem = data as { title?: string; code?: string; errors?: Record<string, string> } | undefined
  if (!problem?.title) throw new NoAnswerError()
  if (problem.code === 'passkey_needed' || problem.code === 'passkey_missing') window.dispatchEvent(new Event(accountChangedEvent))
  throw new ApiError(response.status, problem.code ?? 'unknown', say(problem.title), Object.fromEntries(Object.entries(problem.errors ?? {}).map(([field, message]) => [field, say(message)])))
}

export const api = {
  get: <T>(path: string, timeout?: number) => request<T>('GET', path, undefined, timeout),
  post: <T>(path: string, body?: unknown, timeout?: number) => request<T>('POST', path, body, timeout),
  /** Large books take a while. */
  file: (path: string, body: unknown) => request<Blob>('POST', path, body, 180_000, true),
  /** Something to look at in a tab of its own: a file, or a page of somebody else. */
  open: async (path: string) => {
    const file = await request<Blob>('GET', path, undefined, patience, true)
    return file.type.startsWith('application/json') ? (JSON.parse(await file.text()) as { page: string }).page : URL.createObjectURL(file)
  },
  put: <T>(path: string, body: unknown) => request<T>('PUT', path, body),
}
