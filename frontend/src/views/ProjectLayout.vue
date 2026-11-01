<script setup lang="ts">
import { ref, watch } from 'vue'
import { RouterView } from 'vue-router'
import { ApiError } from '@/api'
import { useProjectStore } from '@/stores/project'
import { forgetProject, rememberProject } from '@/utils/lastProject'

const props = defineProps<{ projectKey: string }>()

const store = useProjectStore()
const error = ref<string | null>(null)

watch(
  () => props.projectKey,
  async (key) => {
    error.value = null
    try {
      await store.open(key)
      if (store.project) rememberProject(store.project.key)
    } catch (e) {
      const notFound = e instanceof ApiError && e.status === 404
      if (notFound) forgetProject()
      error.value = notFound ? 'Project not found.' : 'Could not load project.'
    }
  },
  { immediate: true },
)
</script>

<template>
  <div v-if="error" class="p-6 text-sm text-red-600 dark:text-red-400">{{ error }}</div>
  <div v-else-if="store.project" class="flex flex-1 flex-col">
    <div class="border-b border-slate-200 px-4 py-3 dark:border-slate-800">
      <div class="flex items-baseline gap-2">
        <span class="font-mono text-xs font-semibold text-indigo-600 dark:text-indigo-400">
          {{ store.project.key }}
        </span>
        <h1 class="text-lg font-semibold tracking-tight">{{ store.project.name }}</h1>
      </div>
    </div>
    <RouterView />
  </div>
  <div v-else class="p-6 text-sm text-slate-500">Loading…</div>
</template>
