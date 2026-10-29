<script setup lang="ts">
import type { IssuePriority } from '@/api'

defineProps<{ priority: IssuePriority }>()

const styles: Record<IssuePriority, { symbol: string; class: string }> = {
  Low: { symbol: '↓', class: 'text-sky-500' },
  Medium: { symbol: '=', class: 'text-amber-500' },
  High: { symbol: '↑', class: 'text-orange-500' },
  Critical: { symbol: '⇈', class: 'text-red-600 dark:text-red-400' },
}
</script>

<template>
  <span class="text-sm leading-none font-bold" :class="styles[priority].class" :title="priority">
    {{ styles[priority].symbol }}
  </span>
</template>
