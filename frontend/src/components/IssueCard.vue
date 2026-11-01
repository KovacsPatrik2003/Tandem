<script setup lang="ts">
import { RouterLink } from 'vue-router'
import type { IssueSummary } from '@/api'
import IssueTypeIcon from './IssueTypeIcon.vue'
import PriorityIcon from './PriorityIcon.vue'
import LabelChip from './LabelChip.vue'
import UserAvatar from './UserAvatar.vue'
import ProjectFlag from './ProjectFlag.vue'
import { formatDueDate, isOverdue } from '@/utils/format'

defineProps<{ issue: IssueSummary }>()
</script>

<template>
  <RouterLink
    :to="{ name: 'issue', params: { projectKey: issue.projectKey, number: issue.number } }"
    class="card flex h-44 flex-col gap-3 p-4 text-sm hover:border-indigo-400 dark:hover:border-indigo-500"
    draggable="false"
  >
    <!-- Fixed height: the title is clamped to two lines and labels to one row (the rest is hidden). -->
    <div class="flex items-center gap-2 text-xs text-slate-500 dark:text-slate-400">
      <ProjectFlag :project-key="issue.projectKey" />
      <IssueTypeIcon :type="issue.type" />
      <span class="font-medium">{{ issue.key }}</span>
    </div>
    <p class="line-clamp-2 leading-snug font-medium" :title="issue.title">{{ issue.title }}</p>
    <div
      class="flex h-5 shrink-0 flex-wrap gap-1 overflow-hidden"
      :title="issue.labels.map((l) => l.name).join(', ') || undefined"
    >
      <LabelChip v-for="label in issue.labels" :key="label.id" :label="label" />
    </div>
    <div class="mt-auto flex items-center gap-3 text-xs text-slate-500 dark:text-slate-400">
      <PriorityIcon :priority="issue.priority" />
      <span
        v-if="issue.dueDate"
        :class="{ 'text-red-600 dark:text-red-400': isOverdue(issue.dueDate, issue.status) }"
      >
        {{ formatDueDate(issue.dueDate) }}
      </span>
      <span v-if="issue.commentCount" title="Comments">💬 {{ issue.commentCount }}</span>
      <span class="flex-1" />
      <UserAvatar :user="issue.assignee" size="md" />
    </div>
  </RouterLink>
</template>
