import { defineStore } from 'pinia'
import { ref } from 'vue'
import { labelsApi, projectsApi, usersApi, type Label, type Project, type UserRef } from '@/api'

/** The project currently open, plus the reference data its screens need (labels, users). */
export const useProjectStore = defineStore('project', () => {
  const project = ref<Project | null>(null)
  const labels = ref<Label[]>([])
  const users = ref<UserRef[]>([])

  async function open(key: string) {
    if (project.value?.key === key.toUpperCase()) return
    project.value = null
    const [p, l, u] = await Promise.all([
      projectsApi.get(key),
      labelsApi.list(key),
      users.value.length > 0 ? Promise.resolve(users.value) : usersApi.list(),
    ])
    project.value = p
    labels.value = l
    users.value = u
  }

  async function createLabel(name: string, color: string) {
    if (!project.value) throw new Error('No project open.')
    const label = await labelsApi.create(project.value.key, { name, color })
    labels.value = [...labels.value, label].sort((a, b) => a.name.localeCompare(b.name))
    return label
  }

  function close() {
    project.value = null
    labels.value = []
  }

  return { project, labels, users, open, createLabel, close }
})
