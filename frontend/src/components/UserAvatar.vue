<script setup lang="ts">
import { computed } from 'vue'
import type { UserRef } from '@/api'

const props = defineProps<{ user: UserRef | null; size?: 'sm' | 'md' }>()

const initials = computed(() =>
  (props.user?.displayName ?? '')
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase())
    .join(''),
)

// Stable color per user so the two of you are easy to tell apart.
const palette = ['bg-indigo-500', 'bg-pink-500', 'bg-teal-500', 'bg-amber-500', 'bg-violet-500']
const color = computed(() => {
  const id = props.user?.id ?? ''
  let hash = 0
  for (const char of id) hash = (hash * 31 + char.charCodeAt(0)) >>> 0
  return palette[hash % palette.length]
})
</script>

<template>
  <span
    v-if="user"
    class="inline-flex shrink-0 items-center justify-center rounded-full font-semibold text-white"
    :class="[color, size === 'md' ? 'size-7 text-xs' : 'size-5 text-[10px]']"
    :title="user.displayName"
  >
    {{ initials }}
  </span>
  <span
    v-else
    class="inline-flex shrink-0 items-center justify-center rounded-full border border-dashed border-slate-400 dark:border-slate-600"
    :class="size === 'md' ? 'size-7' : 'size-5'"
    title="Unassigned"
  />
</template>
