<script setup lang="ts">
import { nextTick, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { ApiError, ISSUE_TYPES, type IssueStatus, type IssueType } from '@/api'
import { useBoardStore } from '@/stores/board'
import { useProjectsStore } from '@/stores/projects'
import { getLastProjectKey, rememberProject } from '@/utils/lastProject'

const props = defineProps<{ status: IssueStatus }>()

const board = useBoardStore()
const projects = useProjectsStore()
const open = ref(false)
const projectKey = ref('')
const title = ref('')
const type = ref<IssueType>('Task')
const saving = ref(false)
const error = ref<string | null>(null)
const input = ref<HTMLInputElement | null>(null)

async function start() {
  // Default to the project used last, so a series of issues for one project needs no re-picking.
  const last = getLastProjectKey()
  projectKey.value =
    projects.projects.find((p) => p.key === last)?.key ?? projects.projects[0]?.key ?? ''
  open.value = true
  await nextTick()
  input.value?.focus()
}

function cancel() {
  open.value = false
  title.value = ''
  error.value = null
}

async function submit() {
  if (!title.value.trim() || !projectKey.value) return
  saving.value = true
  error.value = null
  try {
    await board.create(projectKey.value, {
      title: title.value.trim(),
      type: type.value,
      status: props.status,
      priority: 'Medium',
    })
    rememberProject(projectKey.value)
    title.value = ''
    input.value?.focus()
  } catch (e) {
    error.value = e instanceof ApiError ? e.messages.join(' ') : 'Could not create the issue.'
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <div v-if="open && projects.projects.length === 0" class="card space-y-2 p-2 text-sm">
    <p class="text-slate-500 dark:text-slate-400">Issues belong to a project.</p>
    <div class="flex items-center gap-2">
      <RouterLink :to="{ name: 'projects' }" class="btn-primary py-1">
        Create a project first
      </RouterLink>
      <button type="button" class="btn-secondary py-1" @click="cancel">Cancel</button>
    </div>
  </div>
  <form v-else-if="open" class="card space-y-2 p-2" @submit.prevent="submit" @keydown.esc="cancel">
    <input
      ref="input"
      v-model="title"
      class="input"
      placeholder="What needs to be done?"
      maxlength="200"
    />
    <div class="flex flex-wrap items-center gap-2">
      <select v-model="projectKey" class="input w-auto py-1" title="Project">
        <option v-for="p in projects.projects" :key="p.id" :value="p.key">{{ p.key }}</option>
      </select>
      <select v-model="type" class="input w-auto py-1">
        <option v-for="t in ISSUE_TYPES" :key="t" :value="t">{{ t }}</option>
      </select>
      <span class="flex-1" />
      <button type="button" class="btn-secondary py-1" @click="cancel">Cancel</button>
      <button type="submit" class="btn-primary py-1" :disabled="saving || !title.trim()">
        Create
      </button>
    </div>
    <p v-if="error" class="text-xs text-red-600 dark:text-red-400">{{ error }}</p>
  </form>
  <button
    v-else
    class="w-full rounded-md px-2 py-1.5 text-left text-sm text-slate-500 hover:bg-slate-200/60 dark:text-slate-400 dark:hover:bg-slate-800"
    @click="start"
  >
    + Create issue
  </button>
</template>
