<script setup lang="ts">
import { ref, watch } from 'vue'
import { RouterLink, RouterView } from 'vue-router'
import { ApiError } from '@/api'
import { useProjectStore } from '@/stores/project'

const props = defineProps<{ projectKey: string }>()

const store = useProjectStore()
const error = ref<string | null>(null)

watch(
  () => props.projectKey,
  async (key) => {
    error.value = null
    try {
      await store.open(key)
    } catch (e) {
      error.value =
        e instanceof ApiError && e.status === 404 ? 'Project not found.' : 'Could not load project.'
    }
  },
  { immediate: true },
)

const tabs = [
  { name: 'board', label: 'Board' },
  { name: 'backlog', label: 'Backlog' },
] as const
</script>

<template>
  <div v-if="error" class="p-6 text-sm text-red-600 dark:text-red-400">{{ error }}</div>
  <div v-else-if="store.project" class="flex flex-1 flex-col">
    <div class="border-b border-slate-200 px-4 dark:border-slate-800">
      <div class="flex items-baseline gap-2 pt-3">
        <span class="font-mono text-xs font-semibold text-indigo-600 dark:text-indigo-400">
          {{ store.project.key }}
        </span>
        <h1 class="text-lg font-semibold tracking-tight">{{ store.project.name }}</h1>
      </div>
      <nav class="-mb-px flex gap-4">
        <RouterLink
          v-for="tab in tabs"
          :key="tab.name"
          :to="{ name: tab.name, params: { projectKey: store.project.key } }"
          class="border-b-2 border-transparent py-2 text-sm text-slate-500 hover:text-slate-800 dark:text-slate-400 dark:hover:text-slate-200"
          exact-active-class="!border-indigo-500 !text-slate-900 dark:!text-slate-100"
        >
          {{ tab.label }}
        </RouterLink>
      </nav>
    </div>
    <RouterView />
  </div>
  <div v-else class="p-6 text-sm text-slate-500">Loading…</div>
</template>
