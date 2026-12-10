<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import { servedBy } from '@/api'
import { useHeartbeatStore } from '@/stores/heartbeat'

const items = [
  { label: 'Board', route: 'board', icon: 'M4 4h4v16H4zM10 4h4v10h-4zM16 4h4v6h-4z' },
  { label: 'Backlog', route: 'backlog', icon: 'M9 6h11M9 12h11M9 18h11M4 6h.01M4 12h.01M4 18h.01' },
  {
    label: 'Projects',
    route: 'projects',
    icon: 'M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z',
  },
  {
    label: 'Account',
    route: 'account',
    icon: 'M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM4 20a8 8 0 0 1 16 0',
  },
  {
    label: 'System',
    route: 'system',
    icon: 'M4 5h16v6H4zM4 13h16v6H4zM8 8h.01M8 16h.01',
  },
] as const

const heartbeat = useHeartbeatStore()
const version = computed(
  () => heartbeat.latest?.version ?? import.meta.env.VITE_APP_VERSION ?? 'dev',
)
</script>

<template>
  <aside
    class="sticky top-12 flex h-[calc(100vh-3rem)] w-14 shrink-0 flex-col overflow-y-auto border-r border-slate-200 bg-white p-2 md:w-56 md:p-3 dark:border-slate-800 dark:bg-slate-900"
  >
    <nav class="flex flex-col gap-1">
      <RouterLink
        v-for="item in items"
        :key="item.route"
        :to="{ name: item.route }"
        :title="item.label"
        class="flex items-center justify-center gap-3 rounded-md px-2 py-2 text-sm font-medium text-slate-600 hover:bg-slate-100 hover:text-slate-900 md:justify-start md:px-3 dark:text-slate-400 dark:hover:bg-slate-800 dark:hover:text-slate-100"
        active-class="!bg-indigo-50 !text-indigo-700 dark:!bg-indigo-500/10 dark:!text-indigo-300"
      >
        <svg
          class="size-5 shrink-0"
          viewBox="0 0 24 24"
          fill="none"
          stroke="currentColor"
          stroke-width="2"
          stroke-linecap="round"
          stroke-linejoin="round"
          aria-hidden="true"
        >
          <path :d="item.icon" />
        </svg>
        <span class="hidden md:inline">{{ item.label }}</span>
      </RouterLink>
    </nav>
    <RouterLink
      :to="{ name: 'system' }"
      class="mt-auto hidden space-y-0.5 border-t border-slate-200 px-3 pt-3 font-mono text-[11px] leading-4 text-slate-400 hover:text-slate-600 md:block dark:border-slate-800 dark:hover:text-slate-300"
      title="Which replicas served the latest requests"
    >
      <div class="truncate">web: {{ servedBy.web || '–' }}</div>
      <div class="truncate">api: {{ servedBy.api || '–' }}</div>
      <div>v{{ version }}</div>
    </RouterLink>
  </aside>
</template>
