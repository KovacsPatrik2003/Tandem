<script setup lang="ts">
import { ref } from 'vue'
import MarkdownView from './MarkdownView.vue'

defineProps<{ placeholder?: string; rows?: number }>()
const model = defineModel<string>({ required: true })

const mode = ref<'write' | 'preview'>('write')
</script>

<template>
  <div class="rounded-md border border-slate-300 dark:border-slate-700">
    <div class="flex gap-1 border-b border-slate-200 px-2 pt-1 text-xs dark:border-slate-800">
      <button
        v-for="tab in ['write', 'preview'] as const"
        :key="tab"
        type="button"
        class="rounded-t px-2 py-1 capitalize"
        :class="
          mode === tab
            ? 'bg-slate-100 font-medium dark:bg-slate-800'
            : 'text-slate-500 hover:text-slate-700 dark:hover:text-slate-300'
        "
        @click="mode = tab"
      >
        {{ tab }}
      </button>
      <span class="ml-auto self-center text-slate-400">Markdown supported</span>
    </div>
    <textarea
      v-if="mode === 'write'"
      v-model="model"
      class="block w-full resize-y bg-transparent px-3 py-2 font-mono text-sm focus:outline-none"
      :rows="rows ?? 8"
      :placeholder="placeholder"
    />
    <div v-else class="min-h-24 px-3 py-2">
      <MarkdownView v-if="model.trim()" :source="model" />
      <p v-else class="text-sm text-slate-400">Nothing to preview.</p>
    </div>
  </div>
</template>
