import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import {
  issuesApi,
  ISSUE_STATUSES,
  type CreateIssueRequest,
  type IssueStatus,
  type IssueSummary,
} from '@/api'

/** Issues of all projects grouped into board columns, with optimistic drag & drop. */
export const useBoardStore = defineStore('board', () => {
  const issues = ref<IssueSummary[]>([])
  const loading = ref(false)

  const columns = computed(() => {
    const byStatus = Object.fromEntries(
      ISSUE_STATUSES.map((s) => [s, [] as IssueSummary[]]),
    ) as Record<IssueStatus, IssueSummary[]>
    for (const issue of issues.value) byStatus[issue.status].push(issue)
    for (const column of Object.values(byStatus))
      column.sort((a, b) => a.rank - b.rank || a.id - b.id)
    return byStatus
  })

  async function load() {
    loading.value = true
    try {
      issues.value = await issuesApi.listBoard()
    } finally {
      loading.value = false
    }
  }

  async function create(projectKey: string, request: CreateIssueRequest) {
    await issuesApi.create(projectKey, request)
    await load()
  }

  /** Moves an issue to `position` within `status`; reloads from the server if the move fails. */
  async function move(issue: IssueSummary, status: IssueStatus, position: number) {
    const target = columns.value[status].filter((i) => i.id !== issue.id)
    const clamped = Math.min(Math.max(position, 0), target.length)
    target.splice(clamped, 0, issue)
    issue.status = status
    target.forEach((i, rank) => (i.rank = rank))

    try {
      await issuesApi.move(issue.projectKey, issue.number, status, clamped)
    } catch (error) {
      await load()
      throw error
    }
  }

  return { issues, loading, columns, load, create, move }
})
