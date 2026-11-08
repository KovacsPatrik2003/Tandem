<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { RouterLink, useRoute } from 'vue-router'
import {
  issuesApi,
  labelsApi,
  ISSUE_PRIORITIES,
  ISSUE_STATUSES,
  ISSUE_TYPES,
  STATUS_LABELS,
  type IssueFilter,
  type IssueSummary,
  type Label,
} from '@/api'
import { useProjectStore } from '@/stores/project'
import { useProjectsStore } from '@/stores/projects'
import IssueTypeIcon from '@/components/IssueTypeIcon.vue'
import PriorityIcon from '@/components/PriorityIcon.vue'
import LabelChip from '@/components/LabelChip.vue'
import ProjectFlag from '@/components/ProjectFlag.vue'
import UserAvatar from '@/components/UserAvatar.vue'
import { formatDueDate, formatRelative, isOverdue } from '@/utils/format'

const route = useRoute()
const store = useProjectStore()
const projects = useProjectsStore()
const issues = ref<IssueSummary[]>([])
const labels = ref<Label[]>([])
const loading = ref(false)
const error = ref<string | null>(null)

const filter = reactive<Required<{ [K in keyof IssueFilter]: IssueFilter[K] | '' }>>({
  project: typeof route.query.project === 'string' ? route.query.project.toUpperCase() : '',
  q: '',
  status: '',
  type: '',
  priority: '',
  assignee: '',
  labelId: '',
})

const hasFilter = computed(() => Object.values(filter).some((v) => v !== ''))

/** `null` keeps the board order (status, then rank). */
const numberSort = ref<'asc' | 'desc' | null>(null)

function toggleNumberSort() {
  numberSort.value = numberSort.value === null ? 'asc' : numberSort.value === 'asc' ? 'desc' : null
}

const sortedIssues = computed(() => {
  if (numberSort.value === null) return issues.value
  const direction = numberSort.value === 'asc' ? 1 : -1
  return [...issues.value].sort(
    (a, b) => direction * (a.number - b.number) || a.projectKey.localeCompare(b.projectKey),
  )
})

function clearFilter() {
  Object.assign(filter, {
    project: '',
    q: '',
    status: '',
    type: '',
    priority: '',
    assignee: '',
    labelId: '',
  })
}

onMounted(async () => {
  try {
    await Promise.all([projects.load(), store.loadUsers()])
  } catch {
    error.value = 'Could not load projects or users.'
  }
})

// Labels belong to one project, so the label filter needs a project; declared before the
// reload watcher so a project switch clears the label in the same reload.
watch(
  () => filter.project,
  async (key) => {
    filter.labelId = ''
    labels.value = []
    if (!key) return
    try {
      labels.value = await labelsApi.list(key)
    } catch {
      // The label filter just stays empty.
    }
  },
  { immediate: true },
)

let requestId = 0
async function load() {
  const current = ++requestId
  loading.value = true
  error.value = null
  try {
    const query: IssueFilter = Object.fromEntries(
      Object.entries(filter).filter(([, value]) => value !== ''),
    )
    const result = await issuesApi.listAll(query)
    // Ignore responses of superseded requests (fast typing).
    if (current !== requestId) return
    const statusOrder = (i: IssueSummary) => ISSUE_STATUSES.indexOf(i.status)
    issues.value = result.sort((a, b) => statusOrder(a) - statusOrder(b) || a.rank - b.rank)
  } catch {
    if (current === requestId) error.value = 'Could not load issues.'
  } finally {
    if (current === requestId) loading.value = false
  }
}

let debounce: ReturnType<typeof setTimeout> | undefined
watch(
  () => filter.q,
  () => {
    clearTimeout(debounce)
    debounce = setTimeout(load, 250)
  },
)
watch(
  () => [
    filter.project,
    filter.status,
    filter.type,
    filter.priority,
    filter.assignee,
    filter.labelId,
  ],
  load,
  { immediate: true },
)
</script>

<template>
  <div class="space-y-4 p-4">
    <h1 class="text-lg font-semibold tracking-tight">Backlog</h1>
    <div class="flex flex-wrap items-center gap-2">
      <input
        v-model="filter.q"
        class="input w-64"
        type="search"
        placeholder="Search title, description or key…"
      />
      <select v-model="filter.project" class="input w-auto">
        <option value="">All projects</option>
        <option v-for="p in projects.projects" :key="p.id" :value="p.key">
          {{ p.key }} · {{ p.name }}
        </option>
      </select>
      <select v-model="filter.status" class="input w-auto">
        <option value="">All statuses</option>
        <option v-for="s in ISSUE_STATUSES" :key="s" :value="s">{{ STATUS_LABELS[s] }}</option>
      </select>
      <select v-model="filter.assignee" class="input w-auto">
        <option value="">Any assignee</option>
        <option value="none">Unassigned</option>
        <option v-for="u in store.users" :key="u.id" :value="u.id">{{ u.displayName }}</option>
      </select>
      <select v-model="filter.type" class="input w-auto">
        <option value="">All types</option>
        <option v-for="t in ISSUE_TYPES" :key="t" :value="t">{{ t }}</option>
      </select>
      <select v-model="filter.priority" class="input w-auto">
        <option value="">All priorities</option>
        <option v-for="p in ISSUE_PRIORITIES" :key="p" :value="p">{{ p }}</option>
      </select>
      <select
        v-model="filter.labelId"
        class="input w-auto"
        :disabled="!filter.project"
        :title="filter.project ? undefined : 'Labels belong to a project: pick one first'"
      >
        <option value="">All labels</option>
        <option v-for="l in labels" :key="l.id" :value="l.id">{{ l.name }}</option>
      </select>
      <button v-if="hasFilter" class="btn-secondary" @click="clearFilter">Clear</button>
    </div>

    <p v-if="error" class="text-sm text-red-600 dark:text-red-400">{{ error }}</p>

    <div class="card overflow-x-auto">
      <table class="w-full text-sm">
        <thead
          class="border-b border-slate-200 text-left text-xs text-slate-500 uppercase dark:border-slate-800 dark:text-slate-400"
        >
          <tr>
            <th
              class="px-3 py-2 font-medium"
              :aria-sort="
                numberSort === 'asc' ? 'ascending' : numberSort === 'desc' ? 'descending' : 'none'
              "
            >
              <button
                type="button"
                class="inline-flex items-center gap-1 uppercase hover:text-slate-700 dark:hover:text-slate-200"
                title="Sort by issue number"
                @click="toggleNumberSort"
              >
                Key
                <span v-if="numberSort" aria-hidden="true">{{
                  numberSort === 'asc' ? '↑' : '↓'
                }}</span>
              </button>
            </th>
            <th class="px-3 py-2 font-medium">Title</th>
            <th class="px-3 py-2 font-medium">Status</th>
            <th class="px-3 py-2 font-medium">Assignee</th>
            <th class="px-3 py-2 font-medium">Due</th>
            <th class="px-3 py-2 font-medium">Updated</th>
          </tr>
        </thead>
        <tbody :class="{ 'opacity-60': loading }">
          <tr
            v-for="issue in sortedIssues"
            :key="issue.id"
            class="border-b border-slate-100 last:border-0 hover:bg-slate-50 dark:border-slate-800/60 dark:hover:bg-slate-800/40"
          >
            <td class="px-3 py-2 whitespace-nowrap">
              <span class="flex items-center gap-2">
                <ProjectFlag :project-key="issue.projectKey" />
                <IssueTypeIcon :type="issue.type" />
                <PriorityIcon :priority="issue.priority" />
                <span class="font-mono text-xs text-slate-500">{{ issue.key }}</span>
              </span>
            </td>
            <td class="px-3 py-2">
              <RouterLink
                :to="{
                  name: 'issue',
                  params: { projectKey: issue.projectKey, number: issue.number },
                }"
                class="hover:text-indigo-600 hover:underline dark:hover:text-indigo-400"
              >
                {{ issue.title }}
              </RouterLink>
              <span
                v-if="issue.labels.length"
                class="ml-2 inline-flex flex-wrap gap-1 align-middle"
              >
                <LabelChip v-for="label in issue.labels" :key="label.id" :label="label" />
              </span>
            </td>
            <td class="px-3 py-2 whitespace-nowrap">{{ STATUS_LABELS[issue.status] }}</td>
            <td class="px-3 py-2 whitespace-nowrap">
              <span class="flex items-center gap-2">
                <UserAvatar :user="issue.assignee" />
                <span class="text-slate-600 dark:text-slate-300">
                  {{ issue.assignee?.displayName ?? '—' }}
                </span>
              </span>
            </td>
            <td
              class="px-3 py-2 whitespace-nowrap"
              :class="{
                'text-red-600 dark:text-red-400':
                  issue.dueDate && isOverdue(issue.dueDate, issue.status),
              }"
            >
              {{ issue.dueDate ? formatDueDate(issue.dueDate) : '' }}
            </td>
            <td class="px-3 py-2 whitespace-nowrap text-slate-500">
              {{ formatRelative(issue.updatedAt) }}
            </td>
          </tr>
          <tr v-if="!loading && issues.length === 0">
            <td colspan="6" class="px-3 py-6 text-center text-slate-500">
              {{ hasFilter ? 'No issues match the filters.' : 'No issues yet.' }}
            </td>
          </tr>
        </tbody>
      </table>
    </div>
  </div>
</template>
