import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { labelsApi, projectsApi, usersApi, type Label, type Project, type UserRef } from '@/api'

// Static class strings so Tailwind keeps them; one per user avatar.
const avatarPalette = [
  'bg-indigo-500',
  'bg-pink-500',
  'bg-teal-500',
  'bg-amber-500',
  'bg-violet-500',
]

/** The project currently open, plus the reference data its screens need (labels, users). */
export const useProjectStore = defineStore('project', () => {
  const project = ref<Project | null>(null)
  const labels = ref<Label[]>([])
  const users = ref<UserRef[]>([])

  async function open(key: string) {
    if (project.value?.key === key.toUpperCase()) return
    project.value = null
    const [p, l] = await Promise.all([projectsApi.get(key), labelsApi.list(key), loadUsers()])
    project.value = p
    labels.value = l
  }

  /** Users are the same for every project, so they are fetched once. */
  async function loadUsers() {
    if (users.value.length === 0) users.value = await usersApi.list()
  }

  // Assigned in user id order (not by name, so a rename keeps the color); the first five users
  // never share a color.
  const avatarColors = computed(
    () =>
      new Map(
        [...users.value]
          .sort((a, b) => a.id.localeCompare(b.id))
          .map((u, index) => [u.id, avatarPalette[index % avatarPalette.length]]),
      ),
  )

  function avatarColorOf(userId: string) {
    return avatarColors.value.get(userId) ?? 'bg-slate-400'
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

  return { project, labels, users, open, loadUsers, avatarColorOf, createLabel, close }
})
