<script setup lang="ts">
import { ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import {
  ApiError,
  commentsApi,
  issuesApi,
  ISSUE_PRIORITIES,
  ISSUE_STATUSES,
  ISSUE_TYPES,
  STATUS_LABELS,
  type Comment,
  type IssueDetail,
  type IssueHistoryEntry,
  type UpdateIssueRequest,
} from '@/api'
import { useProjectStore } from '@/stores/project'
import IssueTypeIcon from '@/components/IssueTypeIcon.vue'
import LabelPicker from '@/components/LabelPicker.vue'
import MarkdownEditor from '@/components/MarkdownEditor.vue'
import MarkdownView from '@/components/MarkdownView.vue'
import UserAvatar from '@/components/UserAvatar.vue'
import { formatDateTime, formatRelative } from '@/utils/format'

const props = defineProps<{ projectKey: string; number: number }>()

const store = useProjectStore()
const issue = ref<IssueDetail | null>(null)
const comments = ref<Comment[]>([])
const history = ref<IssueHistoryEntry[]>([])
const loadError = ref<string | null>(null)
const saveError = ref<string | null>(null)
const saving = ref(false)
const tab = ref<'comments' | 'history'>('comments')

const key = () => props.projectKey.toUpperCase()

async function load() {
  loadError.value = null
  try {
    const [i, c, h] = await Promise.all([
      issuesApi.get(key(), props.number),
      commentsApi.list(key(), props.number),
      issuesApi.history(key(), props.number),
    ])
    issue.value = i
    comments.value = c
    history.value = h
  } catch (e) {
    loadError.value =
      e instanceof ApiError && e.status === 404 ? 'Issue not found.' : 'Could not load the issue.'
  }
}

watch(() => [props.projectKey, props.number], load, { immediate: true })

/** Saves the issue with the given fields changed (the API takes the full editable state). */
async function save(patch: Partial<UpdateIssueRequest>) {
  if (!issue.value) return false
  const current = issue.value
  const body: UpdateIssueRequest = {
    title: current.title,
    description: current.description,
    type: current.type,
    status: current.status,
    priority: current.priority,
    assigneeId: current.assignee?.id ?? null,
    dueDate: current.dueDate,
    labelIds: current.labels.map((l) => l.id),
    ...patch,
  }
  saving.value = true
  saveError.value = null
  try {
    issue.value = await issuesApi.update(key(), props.number, body)
    history.value = await issuesApi.history(key(), props.number)
    return true
  } catch (e) {
    saveError.value = e instanceof ApiError ? e.messages.join(' ') : 'Saving failed.'
    return false
  } finally {
    saving.value = false
  }
}

function onSelect(field: 'status' | 'type' | 'priority' | 'assigneeId' | 'dueDate', event: Event) {
  const value = (event.target as HTMLSelectElement | HTMLInputElement).value
  save({ [field]: value === '' ? null : value })
}

// --- title ---
const editingTitle = ref(false)
const titleDraft = ref('')
function editTitle() {
  titleDraft.value = issue.value?.title ?? ''
  editingTitle.value = true
}
async function saveTitle() {
  const title = titleDraft.value.trim()
  if (!title || title === issue.value?.title) {
    editingTitle.value = false
    return
  }
  if (await save({ title })) editingTitle.value = false
}

// --- description ---
const editingDescription = ref(false)
const descriptionDraft = ref('')
function editDescription() {
  descriptionDraft.value = issue.value?.description ?? ''
  editingDescription.value = true
}
async function saveDescription() {
  if (await save({ description: descriptionDraft.value.trim() || null }))
    editingDescription.value = false
}

// --- comments ---
const commentDraft = ref('')
const commentError = ref<string | null>(null)
const posting = ref(false)
async function postComment() {
  if (!commentDraft.value.trim()) return
  posting.value = true
  commentError.value = null
  try {
    comments.value.push(await commentsApi.create(key(), props.number, commentDraft.value))
    commentDraft.value = ''
  } catch (e) {
    commentError.value = e instanceof ApiError ? e.messages.join(' ') : 'Posting failed.'
  } finally {
    posting.value = false
  }
}

const fieldNames: Record<string, string> = { DueDate: 'due date' }
function describeField(field: string) {
  return fieldNames[field] ?? field.toLowerCase()
}
function describeValue(field: string, value: string | null) {
  if (value === null) return 'none'
  if (field === 'Status') return STATUS_LABELS[value as keyof typeof STATUS_LABELS] ?? value
  if (field === 'Description') return value.length > 80 ? `${value.slice(0, 80)}…` : value
  return value
}
</script>

<template>
  <div v-if="loadError" class="p-6 text-sm text-red-600 dark:text-red-400">{{ loadError }}</div>
  <div v-else-if="issue" class="mx-auto grid w-full max-w-6xl gap-6 p-6 lg:grid-cols-[1fr_18rem]">
    <div class="min-w-0 space-y-6">
      <div class="space-y-2">
        <div class="flex items-center gap-2 text-sm text-slate-500">
          <RouterLink
            :to="{ name: 'board', params: { projectKey: issue.projectKey } }"
            class="hover:underline"
          >
            {{ store.project?.name }}
          </RouterLink>
          <span>/</span>
          <IssueTypeIcon :type="issue.type" />
          <span class="font-mono">{{ issue.key }}</span>
        </div>
        <form v-if="editingTitle" class="flex gap-2" @submit.prevent="saveTitle">
          <input
            v-model="titleDraft"
            class="input text-xl font-semibold"
            maxlength="200"
            autofocus
            @keydown.esc="editingTitle = false"
          />
          <button class="btn-primary" type="submit" :disabled="saving">Save</button>
          <button class="btn-secondary" type="button" @click="editingTitle = false">Cancel</button>
        </form>
        <h1
          v-else
          class="-mx-1 cursor-text rounded px-1 text-2xl font-semibold tracking-tight hover:bg-slate-100 dark:hover:bg-slate-800"
          title="Click to edit"
          @click="editTitle"
        >
          {{ issue.title }}
        </h1>
      </div>

      <p v-if="saveError" class="text-sm text-red-600 dark:text-red-400" role="alert">
        {{ saveError }}
      </p>

      <section class="space-y-2">
        <div class="flex items-center justify-between">
          <h2 class="label mb-0">Description</h2>
          <button
            v-if="!editingDescription"
            class="text-xs text-indigo-600 hover:underline dark:text-indigo-400"
            @click="editDescription"
          >
            Edit
          </button>
        </div>
        <div v-if="editingDescription" class="space-y-2">
          <MarkdownEditor v-model="descriptionDraft" :rows="12" />
          <div class="flex justify-end gap-2">
            <button class="btn-secondary" @click="editingDescription = false">Cancel</button>
            <button class="btn-primary" :disabled="saving" @click="saveDescription">Save</button>
          </div>
        </div>
        <MarkdownView v-else-if="issue.description" :source="issue.description" />
        <button
          v-else
          class="w-full rounded-md border border-dashed border-slate-300 p-4 text-left text-sm text-slate-400 hover:border-slate-400 dark:border-slate-700"
          @click="editDescription"
        >
          Add a description…
        </button>
      </section>

      <section class="space-y-4">
        <div class="flex gap-4 border-b border-slate-200 text-sm dark:border-slate-800">
          <button
            v-for="t in ['comments', 'history'] as const"
            :key="t"
            class="-mb-px border-b-2 py-2 capitalize"
            :class="
              tab === t
                ? 'border-indigo-500 font-medium'
                : 'border-transparent text-slate-500 hover:text-slate-700 dark:hover:text-slate-300'
            "
            @click="tab = t"
          >
            {{ t }}
            <span class="text-xs text-slate-400">
              {{ t === 'comments' ? comments.length : history.length }}
            </span>
          </button>
        </div>

        <template v-if="tab === 'comments'">
          <article v-for="comment in comments" :key="comment.id" class="flex gap-3">
            <UserAvatar :user="comment.author" size="md" />
            <div class="min-w-0 flex-1">
              <p class="text-sm">
                <span class="font-medium">{{ comment.author.displayName }}</span>
                <span
                  class="ml-2 text-xs text-slate-500"
                  :title="formatDateTime(comment.createdAt)"
                >
                  {{ formatRelative(comment.createdAt) }}
                </span>
              </p>
              <MarkdownView :source="comment.body" class="mt-1" />
            </div>
          </article>
          <form class="space-y-2" @submit.prevent="postComment">
            <MarkdownEditor v-model="commentDraft" :rows="3" placeholder="Add a comment…" />
            <p v-if="commentError" class="text-sm text-red-600 dark:text-red-400">
              {{ commentError }}
            </p>
            <div class="flex justify-end">
              <button class="btn-primary" type="submit" :disabled="posting || !commentDraft.trim()">
                Comment
              </button>
            </div>
          </form>
        </template>

        <ol v-else class="space-y-3">
          <li v-for="entry in history" :key="entry.id" class="flex gap-3 text-sm">
            <UserAvatar :user="entry.changedBy" />
            <p class="min-w-0 flex-1">
              <span class="font-medium">{{ entry.changedBy.displayName }}</span>
              changed {{ describeField(entry.field) }}
              <span class="text-slate-500 line-through">
                {{ describeValue(entry.field, entry.oldValue) }}
              </span>
              →
              <span>{{ describeValue(entry.field, entry.newValue) }}</span>
              <span class="ml-2 text-xs text-slate-500" :title="formatDateTime(entry.changedAt)">
                {{ formatRelative(entry.changedAt) }}
              </span>
            </p>
          </li>
          <li v-if="history.length === 0" class="text-sm text-slate-500">No changes yet.</li>
        </ol>
      </section>
    </div>

    <aside class="card h-fit space-y-4 p-4 text-sm" :class="{ 'opacity-70': saving }">
      <div>
        <label class="label" for="status">Status</label>
        <select
          id="status"
          class="input"
          :value="issue.status"
          @change="onSelect('status', $event)"
        >
          <option v-for="s in ISSUE_STATUSES" :key="s" :value="s">{{ STATUS_LABELS[s] }}</option>
        </select>
      </div>
      <div>
        <label class="label" for="assignee">Assignee</label>
        <select
          id="assignee"
          class="input"
          :value="issue.assignee?.id ?? ''"
          @change="onSelect('assigneeId', $event)"
        >
          <option value="">Unassigned</option>
          <option v-for="u in store.users" :key="u.id" :value="u.id">{{ u.displayName }}</option>
        </select>
      </div>
      <div class="grid grid-cols-2 gap-3">
        <div>
          <label class="label" for="type">Type</label>
          <select id="type" class="input" :value="issue.type" @change="onSelect('type', $event)">
            <option v-for="t in ISSUE_TYPES" :key="t" :value="t">{{ t }}</option>
          </select>
        </div>
        <div>
          <label class="label" for="priority">Priority</label>
          <select
            id="priority"
            class="input"
            :value="issue.priority"
            @change="onSelect('priority', $event)"
          >
            <option v-for="p in ISSUE_PRIORITIES" :key="p" :value="p">{{ p }}</option>
          </select>
        </div>
      </div>
      <div>
        <label class="label" for="due">Due date</label>
        <input
          id="due"
          type="date"
          class="input"
          :value="issue.dueDate ?? ''"
          @change="onSelect('dueDate', $event)"
        />
      </div>
      <div>
        <span class="label">Labels</span>
        <LabelPicker :selected="issue.labels" @change="(labelIds) => save({ labelIds })" />
      </div>
      <dl
        class="space-y-1 border-t border-slate-200 pt-3 text-xs text-slate-500 dark:border-slate-800"
      >
        <div class="flex items-center gap-2">
          <dt>Reporter</dt>
          <dd class="flex items-center gap-1">
            <UserAvatar :user="issue.reporter" />
            {{ issue.reporter.displayName }}
          </dd>
        </div>
        <div>
          <dt class="mr-1 inline">Created</dt>
          <dd class="inline">{{ formatDateTime(issue.createdAt) }}</dd>
        </div>
        <div>
          <dt class="mr-1 inline">Updated</dt>
          <dd class="inline">{{ formatDateTime(issue.updatedAt) }}</dd>
        </div>
      </dl>
    </aside>
  </div>
  <div v-else class="p-6 text-sm text-slate-500">Loading…</div>
</template>
