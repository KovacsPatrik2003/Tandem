<script setup lang="ts">
import type { Label } from '@/api'

defineProps<{ label: Label }>()
</script>

<template>
  <span
    class="inline-flex items-center gap-1 rounded-full border border-slate-200 px-2 py-px text-xs dark:border-slate-700"
  >
    <span class="size-2 rounded-full" :style="{ backgroundColor: label.color }" />
    {{ label.name }}
  </span>
</template>
