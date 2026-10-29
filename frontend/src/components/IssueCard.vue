<script setup lang="ts">
import { RouterLink } from 'vue-router'
import type { IssueSummary } from '@/api'
import IssueTypeIcon from './IssueTypeIcon.vue'
import PriorityIcon from './PriorityIcon.vue'
import LabelChip from './LabelChip.vue'
import UserAvatar from './UserAvatar.vue'
import { formatDueDate, isOverdue } from '@/utils/format'

defineProps<{ issue: IssueSummary; projectKey: string }>()
</script>

<template>
  <RouterLink
    :to="{ name: 'issue', params: { projectKey, number: issue.number } }"
    class="card block space-y-2 p-3 text-sm hover:border-indigo-400 dark:hover:border-indigo-500"
    draggable="false"
  >
    <p class="leading-snug">{{ issue.title }}</p>
    <div v-if="issue.labels.length" class="flex flex-wrap gap-1">
      <LabelChip v-for="label in issue.labels" :key="label.id" :label="label" />
    </div>
    <div class="flex items-center gap-2 text-xs text-slate-500 dark:text-slate-400">
      <IssueTypeIcon :type="issue.type" />
      <span class="font-medium">{{ issue.key }}</span>
      <PriorityIcon :priority="issue.priority" />
      <span
        v-if="issue.dueDate"
        :class="{ 'text-red-600 dark:text-red-400': isOverdue(issue.dueDate, issue.status) }"
      >
        {{ formatDueDate(issue.dueDate) }}
      </span>
      <span v-if="issue.commentCount" title="Comments">💬 {{ issue.commentCount }}</span>
      <span class="flex-1" />
      <UserAvatar :user="issue.assignee" />
    </div>
  </RouterLink>
</template>
