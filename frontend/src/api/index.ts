import { http } from './client'
import type { CurrentUser } from './types'

export { ApiError } from './client'
export type * from './types'

export const authApi = {
  login: (email: string, password: string) =>
    http.post<CurrentUser>('/auth/login', { email, password }),
  logout: () => http.post<void>('/auth/logout'),
  me: () => http.get<CurrentUser>('/auth/me'),
}
