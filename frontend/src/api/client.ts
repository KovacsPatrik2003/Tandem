import { recordServedBy } from './servedBy'

/** RFC 7807 problem details as returned by the API. */
export interface ProblemDetails {
  title?: string
  detail?: string
  status?: number
  errors?: Record<string, string[]>
}

export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly problem: ProblemDetails,
  ) {
    super(problem.detail ?? problem.title ?? `Request failed with status ${status}`)
  }

  /** All validation messages flattened, or the main message if there are none. */
  get messages(): string[] {
    const fieldErrors = Object.values(this.problem.errors ?? {}).flat()
    return fieldErrors.length > 0 ? fieldErrors : [this.message]
  }
}

type UnauthorizedHandler = () => void
let onUnauthorized: UnauthorizedHandler | undefined

/** Registered by the app to redirect to the login page when the session expires. */
export function setUnauthorizedHandler(handler: UnauthorizedHandler) {
  onUnauthorized = handler
}

type Query = Record<string, string | number | undefined | null>

const RETRY_DELAY_MS = 300
const TRANSIENT_STATUSES = new Set([502, 503, 504])

async function withRetry(send: () => Promise<Response>): Promise<Response> {
  try {
    const response = await send()
    if (!TRANSIENT_STATUSES.has(response.status)) return response
  } catch (error) {
    // fetch rejects only on network failures.
    if (!(error instanceof TypeError)) throw error
  }
  await new Promise((resolve) => setTimeout(resolve, RETRY_DELAY_MS))
  return send()
}

async function request<T>(method: string, path: string, body?: unknown, query?: Query): Promise<T> {
  const url = new URL(`/api${path}`, window.location.origin)
  for (const [key, value] of Object.entries(query ?? {})) {
    if (value !== undefined && value !== null && value !== '')
      url.searchParams.set(key, String(value))
  }

  const send = () =>
    fetch(url, {
      method,
      credentials: 'same-origin',
      headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    })

  // A GET is safe to repeat: one retry hides the moment an API replica goes away.
  const response = method === 'GET' ? await withRetry(send) : await send()
  recordServedBy(response.headers)

  if (!response.ok) {
    const problem: ProblemDetails = await response.json().catch(() => ({}))
    if (response.status === 401 && !path.startsWith('/auth/')) onUnauthorized?.()
    throw new ApiError(response.status, problem)
  }

  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}

export const http = {
  get: <T>(path: string, query?: Query) => request<T>('GET', path, undefined, query),
  post: <T>(path: string, body?: unknown) => request<T>('POST', path, body ?? {}),
  put: <T>(path: string, body: unknown) => request<T>('PUT', path, body),
  delete: <T = void>(path: string) => request<T>('DELETE', path),
}
