export interface CurrentUser {
  id: string
  email: string
  displayName: string
}

export interface UserRef {
  id: string
  displayName: string
}

export interface Project {
  id: number
  key: string
  name: string
  description: string | null
  issueCount: number
  createdAt: string
}

export interface Label {
  id: number
  name: string
  color: string
}

export const ISSUE_TYPES = ['Task', 'Bug', 'Story'] as const
export type IssueType = (typeof ISSUE_TYPES)[number]

/** Board columns, in display order. */
export const ISSUE_STATUSES = ['Backlog', 'Todo', 'InProgress', 'Review', 'Done'] as const
export type IssueStatus = (typeof ISSUE_STATUSES)[number]

export const ISSUE_PRIORITIES = ['Low', 'Medium', 'High', 'Critical'] as const
export type IssuePriority = (typeof ISSUE_PRIORITIES)[number]

export const STATUS_LABELS: Record<IssueStatus, string> = {
  Backlog: 'Backlog',
  Todo: 'To do',
  InProgress: 'In progress',
  Review: 'Review',
  Done: 'Done',
}

export interface IssueSummary {
  id: number
  key: string
  number: number
  title: string
  type: IssueType
  status: IssueStatus
  priority: IssuePriority
  assignee: UserRef | null
  rank: number
  dueDate: string | null
  labels: Label[]
  commentCount: number
  updatedAt: string
}

export interface IssueDetail {
  id: number
  key: string
  number: number
  projectKey: string
  title: string
  description: string | null
  type: IssueType
  status: IssueStatus
  priority: IssuePriority
  assignee: UserRef | null
  reporter: UserRef
  rank: number
  dueDate: string | null
  labels: Label[]
  createdAt: string
  updatedAt: string
}

export interface IssueHistoryEntry {
  id: number
  changedBy: UserRef
  changedAt: string
  field: string
  oldValue: string | null
  newValue: string | null
}

export interface Comment {
  id: number
  author: UserRef
  body: string
  createdAt: string
}

export interface IssueFilter {
  status?: IssueStatus
  type?: IssueType
  priority?: IssuePriority
  /** User id or `none`. */
  assignee?: string
  labelId?: number
  q?: string
}

export interface CreateIssueRequest {
  title: string
  description?: string | null
  type: IssueType
  status?: IssueStatus
  priority: IssuePriority
  assigneeId?: string | null
  dueDate?: string | null
  labelIds?: number[]
}

export interface UpdateIssueRequest {
  title: string
  description: string | null
  type: IssueType
  status: IssueStatus
  priority: IssuePriority
  assigneeId: string | null
  dueDate: string | null
  labelIds: number[]
}
