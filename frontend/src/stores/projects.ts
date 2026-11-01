import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { projectsApi, type Project } from '@/api'

// Static class strings so Tailwind keeps them; one per project flag.
const palette = [
  'bg-indigo-100 text-indigo-700 dark:bg-indigo-500/20 dark:text-indigo-300',
  'bg-emerald-100 text-emerald-700 dark:bg-emerald-500/20 dark:text-emerald-300',
  'bg-amber-100 text-amber-800 dark:bg-amber-500/20 dark:text-amber-300',
  'bg-rose-100 text-rose-700 dark:bg-rose-500/20 dark:text-rose-300',
  'bg-sky-100 text-sky-700 dark:bg-sky-500/20 dark:text-sky-300',
  'bg-violet-100 text-violet-700 dark:bg-violet-500/20 dark:text-violet-300',
  'bg-teal-100 text-teal-700 dark:bg-teal-500/20 dark:text-teal-300',
  'bg-orange-100 text-orange-700 dark:bg-orange-500/20 dark:text-orange-300',
]

/** All projects, plus the flag color each one shows on the shared board. */
export const useProjectsStore = defineStore('projects', () => {
  const projects = ref<Project[]>([])

  async function load() {
    projects.value = await projectsApi.list()
  }

  // Assigned in creation order, so the first eight projects never share a color.
  const colors = computed(
    () =>
      new Map(
        [...projects.value]
          .sort((a, b) => a.id - b.id)
          .map((p, index) => [p.key, palette[index % palette.length]]),
      ),
  )

  function colorOf(key: string) {
    return (
      colors.value.get(key) ?? 'bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-300'
    )
  }

  function nameOf(key: string) {
    return projects.value.find((p) => p.key === key)?.name ?? key
  }

  return { projects, load, colorOf, nameOf }
})
