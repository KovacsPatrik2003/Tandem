<script setup lang="ts">
import { ref } from 'vue'
import { ApiError, type Label } from '@/api'
import { useProjectStore } from '@/stores/project'
import LabelChip from './LabelChip.vue'

const props = defineProps<{ selected: Label[] }>()
const emit = defineEmits<{ change: [labelIds: number[]] }>()

const store = useProjectStore()
const open = ref(false)
const newName = ref('')
const newColor = ref('#6366f1')
const error = ref<string | null>(null)

function isSelected(label: Label) {
  return props.selected.some((l) => l.id === label.id)
}

function toggle(label: Label) {
  const ids = props.selected.map((l) => l.id)
  emit('change', isSelected(label) ? ids.filter((id) => id !== label.id) : [...ids, label.id])
}

async function create() {
  error.value = null
  try {
    const label = await store.createLabel(newName.value.trim(), newColor.value)
    newName.value = ''
    emit('change', [...props.selected.map((l) => l.id), label.id])
  } catch (e) {
    error.value = e instanceof ApiError ? e.messages.join(' ') : 'Could not create the label.'
  }
}
</script>

<template>
  <div class="space-y-2">
    <div class="flex flex-wrap items-center gap-1">
      <LabelChip v-for="label in selected" :key="label.id" :label="label" />
      <button
        class="text-xs text-indigo-600 hover:underline dark:text-indigo-400"
        @click="open = !open"
      >
        {{ open ? 'Done' : selected.length ? 'Edit' : 'Add labels' }}
      </button>
    </div>
    <div v-if="open" class="space-y-2 rounded-md border border-slate-200 p-2 dark:border-slate-700">
      <label
        v-for="label in store.labels"
        :key="label.id"
        class="flex cursor-pointer items-center gap-2 text-sm"
      >
        <input type="checkbox" :checked="isSelected(label)" @change="toggle(label)" />
        <LabelChip :label="label" />
      </label>
      <p v-if="store.labels.length === 0" class="text-xs text-slate-500">No labels yet.</p>
      <form class="flex items-center gap-1 pt-1" @submit.prevent="create">
        <input
          v-model="newColor"
          type="color"
          class="size-7 shrink-0 cursor-pointer rounded border-0 bg-transparent"
          title="Label color"
        />
        <input v-model="newName" class="input py-1" placeholder="New label" maxlength="50" />
        <button class="btn-secondary py-1" type="submit" :disabled="!newName.trim()">Add</button>
      </form>
      <p v-if="error" class="text-xs text-red-600 dark:text-red-400">{{ error }}</p>
    </div>
  </div>
</template>
