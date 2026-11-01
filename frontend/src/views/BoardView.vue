<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import {
  BOARD_STATUSES,
  ISSUE_STATUSES,
  STATUS_LABELS,
  type IssueStatus,
  type IssueSummary,
} from '@/api'
import { useBoardStore } from '@/stores/board'
import { useProjectStore } from '@/stores/project'
import { useProjectsStore } from '@/stores/projects'
import IssueCard from '@/components/IssueCard.vue'
import QuickCreateIssue from '@/components/QuickCreateIssue.vue'

const board = useBoardStore()
const store = useProjectStore()
const projects = useProjectsStore()
const error = ref<string | null>(null)

onMounted(async () => {
  try {
    await Promise.all([board.load(), projects.load(), store.loadUsers()])
  } catch {
    error.value = 'Could not load the board.'
  }
})

// --- filter (client-side: the board already holds every issue it shows) ---
/** Project key and assignee user id (or `none`); empty means no restriction. */
const filter = reactive({ project: '', assignee: '' })

const hasFilter = computed(() => filter.project !== '' || filter.assignee !== '')

function clearFilter() {
  Object.assign(filter, { project: '', assignee: '' })
}

function matches(issue: IssueSummary) {
  if (filter.project && issue.projectKey !== filter.project) return false
  if (filter.assignee === 'none') return issue.assignee === null
  return !filter.assignee || issue.assignee?.id === filter.assignee
}

/** The board's columns narrowed to the issues matching the filter. */
const columns = computed(() => {
  const visible = {} as Record<IssueStatus, IssueSummary[]>
  for (const s of ISSUE_STATUSES) visible[s] = board.columns[s].filter(matches)
  return visible
})

// --- drag & drop (native HTML5) ---
const dragged = ref<IssueSummary | null>(null)
/** Where the dragged card would land: column + index among the column's other cards. */
const dropTarget = ref<{ status: IssueStatus; position: number } | null>(null)

function onDragStart(event: DragEvent, issue: IssueSummary) {
  dragged.value = issue
  event.dataTransfer?.setData('text/plain', issue.key)
  if (event.dataTransfer) event.dataTransfer.effectAllowed = 'move'
}

function onDragEnd() {
  dragged.value = null
  dropTarget.value = null
}

/** Computes the insertion index from the cursor position relative to the column's other cards. */
function onDragOver(event: DragEvent, status: IssueStatus) {
  if (!dragged.value) return
  event.preventDefault()
  const list = event.currentTarget as HTMLElement
  const cards = [...list.querySelectorAll<HTMLElement>('[data-issue-id]')].filter(
    (el) => Number(el.dataset.issueId) !== dragged.value?.id,
  )
  let position = cards.length
  for (const [index, card] of cards.entries()) {
    const rect = card.getBoundingClientRect()
    if (event.clientY < rect.top + rect.height / 2) {
      position = index
      break
    }
  }
  dropTarget.value = { status, position }
}

async function onDrop(status: IssueStatus) {
  const issue = dragged.value
  const target = dropTarget.value
  onDragEnd()
  if (!issue || !target || target.status !== status) return
  const position = columnPosition(issue, status, target.position)
  if (issue.status === status && board.columns[status].indexOf(issue) === position) return

  error.value = null
  try {
    await board.move(issue, status, position)
  } catch {
    error.value = 'Moving the issue failed; the board was reloaded.'
  }
}

/**
 * Translates a drop index among the visible cards into an index among all the column's cards,
 * so cards hidden by the filter keep their order: the issue lands right before the visible card
 * it was dropped above, or right after the last visible one.
 */
function columnPosition(issue: IssueSummary, status: IssueStatus, visiblePosition: number) {
  const others = board.columns[status].filter((i) => i.id !== issue.id)
  const visible = others.filter(matches)
  const before = visible[visiblePosition]
  if (before) return others.indexOf(before)
  const last = visible.at(-1)
  return last ? others.indexOf(last) + 1 : others.length
}

/** Index of each visible card among the column's visible cards other than the dragged one. */
function othersIndex(status: IssueStatus, issue: IssueSummary) {
  return columns.value[status].filter((i) => i.id !== dragged.value?.id).indexOf(issue)
}

function showMarker(status: IssueStatus, position: number) {
  return dropTarget.value?.status === status && dropTarget.value.position === position
}
</script>

<template>
  <div class="flex min-h-0 flex-1 flex-col">
    <div class="flex flex-wrap items-center gap-2 px-4 pt-4">
      <h1 class="mr-2 text-lg font-semibold tracking-tight">Board</h1>
      <select v-model="filter.project" class="input w-auto">
        <option value="">All projects</option>
        <option v-for="p in projects.projects" :key="p.id" :value="p.key">
          {{ p.key }} · {{ p.name }}
        </option>
      </select>
      <select v-model="filter.assignee" class="input w-auto">
        <option value="">Any assignee</option>
        <option value="none">Unassigned</option>
        <option v-for="u in store.users" :key="u.id" :value="u.id">{{ u.displayName }}</option>
      </select>
      <button v-if="hasFilter" class="btn-secondary" @click="clearFilter">Clear</button>
    </div>
    <p v-if="error" class="px-4 pt-3 text-sm text-red-600 dark:text-red-400">{{ error }}</p>
    <div class="flex flex-1 gap-4 overflow-x-auto p-4">
      <section
        v-for="status in BOARD_STATUSES"
        :key="status"
        class="flex min-w-72 flex-1 basis-0 flex-col rounded-lg bg-slate-100 dark:bg-slate-900/60"
      >
        <header
          class="flex items-center gap-2 px-3 pt-3 pb-2 text-xs font-semibold tracking-wide text-slate-500 uppercase dark:text-slate-400"
        >
          {{ STATUS_LABELS[status] }}
          <span class="rounded-full bg-slate-200 px-1.5 dark:bg-slate-800">
            {{ columns[status].length }}
          </span>
        </header>
        <div
          class="flex min-h-16 flex-1 flex-col gap-3 px-3 pb-3"
          @dragover="onDragOver($event, status)"
          @drop.prevent="onDrop(status)"
        >
          <template v-for="issue in columns[status]" :key="issue.id">
            <div
              v-if="issue.id !== dragged?.id && showMarker(status, othersIndex(status, issue))"
              class="h-1 rounded-full bg-indigo-500"
            />
            <div
              :data-issue-id="issue.id"
              draggable="true"
              class="cursor-grab active:cursor-grabbing"
              :class="{ 'opacity-40': issue.id === dragged?.id }"
              @dragstart="onDragStart($event, issue)"
              @dragend="onDragEnd"
            >
              <IssueCard :issue="issue" />
            </div>
          </template>
          <div
            v-if="showMarker(status, columns[status].filter((i) => i.id !== dragged?.id).length)"
            class="h-1 rounded-full bg-indigo-500"
          />
          <QuickCreateIssue :status="status" />
        </div>
      </section>
    </div>
  </div>
</template>
