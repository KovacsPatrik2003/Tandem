<script setup lang="ts">
import { ref, watch } from 'vue'
import { ISSUE_STATUSES, STATUS_LABELS, type IssueStatus, type IssueSummary } from '@/api'
import { useBoardStore } from '@/stores/board'
import IssueCard from '@/components/IssueCard.vue'
import QuickCreateIssue from '@/components/QuickCreateIssue.vue'

const props = defineProps<{ projectKey: string }>()

const board = useBoardStore()
const error = ref<string | null>(null)

watch(
  () => props.projectKey,
  (key) => board.load(key.toUpperCase()),
  { immediate: true },
)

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
  if (issue.status === status && board.columns[status].indexOf(issue) === target.position) return

  error.value = null
  try {
    await board.move(issue, status, target.position)
  } catch {
    error.value = 'Moving the issue failed; the board was reloaded.'
  }
}

/** Index of each card among the column's cards other than the dragged one. */
function othersIndex(status: IssueStatus, issue: IssueSummary) {
  return board.columns[status].filter((i) => i.id !== dragged.value?.id).indexOf(issue)
}

function showMarker(status: IssueStatus, position: number) {
  return dropTarget.value?.status === status && dropTarget.value.position === position
}
</script>

<template>
  <div class="flex min-h-0 flex-1 flex-col">
    <p v-if="error" class="px-4 pt-3 text-sm text-red-600 dark:text-red-400">{{ error }}</p>
    <div class="flex flex-1 gap-3 overflow-x-auto p-4">
      <section
        v-for="status in ISSUE_STATUSES"
        :key="status"
        class="flex w-72 shrink-0 flex-col rounded-lg bg-slate-100 dark:bg-slate-900/60"
      >
        <header
          class="flex items-center gap-2 px-3 pt-3 pb-2 text-xs font-semibold tracking-wide text-slate-500 uppercase dark:text-slate-400"
        >
          {{ STATUS_LABELS[status] }}
          <span class="rounded-full bg-slate-200 px-1.5 dark:bg-slate-800">
            {{ board.columns[status].length }}
          </span>
        </header>
        <div
          class="flex min-h-16 flex-1 flex-col gap-2 px-2 pb-2"
          @dragover="onDragOver($event, status)"
          @drop.prevent="onDrop(status)"
        >
          <template v-for="issue in board.columns[status]" :key="issue.id">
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
              <IssueCard :issue="issue" :project-key="projectKey.toUpperCase()" />
            </div>
          </template>
          <div
            v-if="
              showMarker(status, board.columns[status].filter((i) => i.id !== dragged?.id).length)
            "
            class="h-1 rounded-full bg-indigo-500"
          />
          <QuickCreateIssue :status="status" />
        </div>
      </section>
    </div>
  </div>
</template>
