<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { ApiError, projectsApi, type Project } from '@/api'

const router = useRouter()

const projects = ref<Project[]>([])
const loading = ref(true)
const showForm = ref(false)
const form = ref({ name: '', key: '', description: '' })
const keyEdited = ref(false)
const errors = ref<string[]>([])
const saving = ref(false)

onMounted(async () => {
  try {
    projects.value = await projectsApi.list()
  } finally {
    loading.value = false
  }
})

// Suggest a key from the name until the user types one: "Tandem App" -> "TA", "Tandem" -> "TAN".
watch(
  () => form.value.name,
  (name) => {
    if (keyEdited.value) return
    const words = name.toUpperCase().match(/[A-Z0-9]+/g) ?? []
    const key = words.length > 1 ? words.map((w) => w[0]).join('') : (words[0] ?? '').slice(0, 3)
    form.value.key = key.replace(/^[0-9]+/, '').slice(0, 10)
  },
)

function onKeyInput(event: Event) {
  keyEdited.value = true
  form.value.key = (event.target as HTMLInputElement).value.toUpperCase()
}

async function create() {
  errors.value = []
  saving.value = true
  try {
    const project = await projectsApi.create({
      key: form.value.key,
      name: form.value.name,
      description: form.value.description || undefined,
    })
    await router.push({ name: 'board', params: { projectKey: project.key } })
  } catch (e) {
    errors.value = e instanceof ApiError ? e.messages : ['Could not create the project.']
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <div class="mx-auto w-full max-w-4xl space-y-6 p-6">
    <div class="flex items-center justify-between">
      <h1 class="text-2xl font-semibold tracking-tight">Projects</h1>
      <button v-if="!showForm" class="btn-primary" @click="showForm = true">New project</button>
    </div>

    <form v-if="showForm" class="card space-y-4 p-4" @submit.prevent="create">
      <div class="grid gap-4 sm:grid-cols-[1fr_8rem]">
        <div>
          <label class="label" for="name">Name</label>
          <input id="name" v-model="form.name" class="input" required maxlength="100" />
        </div>
        <div>
          <label class="label" for="key">Key</label>
          <input
            id="key"
            :value="form.key"
            class="input font-mono uppercase"
            required
            maxlength="10"
            pattern="[A-Z][A-Z0-9]{1,9}"
            title="2-10 upper-case letters or digits, starting with a letter"
            @input="onKeyInput"
          />
        </div>
      </div>
      <div>
        <label class="label" for="description">Description</label>
        <textarea
          id="description"
          v-model="form.description"
          class="input"
          rows="2"
          maxlength="2000"
        />
      </div>
      <ul v-if="errors.length" class="text-sm text-red-600 dark:text-red-400">
        <li v-for="error in errors" :key="error">{{ error }}</li>
      </ul>
      <div class="flex justify-end gap-2">
        <button type="button" class="btn-secondary" @click="showForm = false">Cancel</button>
        <button type="submit" class="btn-primary" :disabled="saving">Create project</button>
      </div>
    </form>

    <p v-if="loading" class="text-sm text-slate-500">Loading…</p>
    <p v-else-if="projects.length === 0 && !showForm" class="text-sm text-slate-500">
      No projects yet. Create the first one.
    </p>
    <div v-else class="grid gap-3 sm:grid-cols-2">
      <RouterLink
        v-for="project in projects"
        :key="project.id"
        :to="{ name: 'board', params: { projectKey: project.key } }"
        class="card block p-4 hover:border-indigo-400 dark:hover:border-indigo-500"
      >
        <div class="flex items-baseline gap-2">
          <span class="font-mono text-xs font-semibold text-indigo-600 dark:text-indigo-400">
            {{ project.key }}
          </span>
          <h2 class="font-medium">{{ project.name }}</h2>
        </div>
        <p
          v-if="project.description"
          class="mt-1 line-clamp-2 text-sm text-slate-500 dark:text-slate-400"
        >
          {{ project.description }}
        </p>
        <p class="mt-2 text-xs text-slate-400">
          {{ project.issueCount }} issue{{ project.issueCount === 1 ? '' : 's' }}
        </p>
      </RouterLink>
    </div>
  </div>
</template>
