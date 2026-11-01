<script setup lang="ts">
import { computed } from 'vue'
import type { UserRef } from '@/api'
import { useProjectStore } from '@/stores/project'

const props = defineProps<{ user: UserRef | null; size?: 'sm' | 'md' }>()
const store = useProjectStore()

const initials = computed(() =>
  (props.user?.displayName ?? '')
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase())
    .join(''),
)

const color = computed(() => store.avatarColorOf(props.user?.id ?? ''))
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
