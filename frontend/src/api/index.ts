import { http } from './client'
import type {
  Comment,
  CreateIssueRequest,
  CurrentUser,
  IssueDetail,
  IssueFilter,
  IssueHistoryEntry,
  IssueStatus,
  IssueSummary,
  Label,
  Project,
  SystemInfo,
  ThemePreference,
  UpdateIssueRequest,
  UserRef,
} from './types'

export { ApiError } from './client'
export { servedBy } from './servedBy'
export * from './types'

export const systemApi = {
  info: () => http.get<SystemInfo>('/system/info'),
}

export const authApi = {
  login: (email: string, password: string) =>
    http.post<CurrentUser>('/auth/login', { email, password }),
  logout: () => http.post<void>('/auth/logout'),
  me: () => http.get<CurrentUser>('/auth/me'),
  changePassword: (currentPassword: string, newPassword: string) =>
    http.post<void>('/auth/change-password', { currentPassword, newPassword }),
  updatePreferences: (theme: ThemePreference) =>
    http.put<CurrentUser>('/auth/preferences', { theme }),
}

export const usersApi = {
  list: () => http.get<UserRef[]>('/users'),
}

export const projectsApi = {
  list: () => http.get<Project[]>('/projects'),
  get: (key: string) => http.get<Project>(`/projects/${key}`),
  create: (body: { key: string; name: string; description?: string }) =>
    http.post<Project>('/projects', body),
}

export const labelsApi = {
  list: (key: string) => http.get<Label[]>(`/projects/${key}/labels`),
  create: (key: string, body: { name: string; color: string }) =>
    http.post<Label>(`/projects/${key}/labels`, body),
  delete: (key: string, id: number) => http.delete(`/projects/${key}/labels/${id}`),
}

export const issuesApi = {
  /** Issues of every project, in board order. */
  listAll: (filter: IssueFilter = {}) => http.get<IssueSummary[]>('/issues', { ...filter }),
  /** What the board shows: every issue except Done ones completed long ago. */
  listBoard: () => http.get<IssueSummary[]>('/issues', { hideOldDone: 'true' }),
  get: (key: string, number: number) => http.get<IssueDetail>(`/projects/${key}/issues/${number}`),
  create: (key: string, body: CreateIssueRequest) =>
    http.post<IssueDetail>(`/projects/${key}/issues`, body),
  update: (key: string, number: number, body: UpdateIssueRequest) =>
    http.put<IssueDetail>(`/projects/${key}/issues/${number}`, body),
  move: (key: string, number: number, status: IssueStatus, position: number) =>
    http.post<void>(`/projects/${key}/issues/${number}/move`, { status, position }),
  history: (key: string, number: number) =>
    http.get<IssueHistoryEntry[]>(`/projects/${key}/issues/${number}/history`),
}

export const commentsApi = {
  list: (key: string, number: number) =>
    http.get<Comment[]>(`/projects/${key}/issues/${number}/comments`),
  create: (key: string, number: number, body: string) =>
    http.post<Comment>(`/projects/${key}/issues/${number}/comments`, { body }),
}
