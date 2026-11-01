<script setup lang="ts">
import { useProjectsStore } from '@/stores/projects'

defineProps<{ projectKey: string }>()

const projects = useProjectsStore()
</script>

<template>
  <span
    class="inline-flex shrink-0 items-center rounded px-1.5 py-0.5 font-mono text-[10px] leading-none font-semibold"
    :class="projects.colorOf(projectKey)"
    :title="projects.nameOf(projectKey)"
  >
    {{ projectKey }}
  </span>
</template>
