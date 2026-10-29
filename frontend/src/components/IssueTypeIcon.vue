<script setup lang="ts">
import type { IssueType } from '@/api'

defineProps<{ type: IssueType }>()

const styles: Record<IssueType, { symbol: string; class: string }> = {
  Task: { symbol: '✓', class: 'bg-sky-500' },
  Bug: { symbol: '●', class: 'bg-red-500' },
  Story: { symbol: '◆', class: 'bg-emerald-500' },
}
</script>

<template>
  <span
    class="inline-flex size-4 shrink-0 items-center justify-center rounded-sm text-[10px] leading-none text-white"
    :class="styles[type].class"
    :title="type"
  >
    {{ styles[type].symbol }}
  </span>
</template>
