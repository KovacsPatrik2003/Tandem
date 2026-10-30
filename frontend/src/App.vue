<script setup lang="ts">
import { RouterLink, RouterView, useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { useTheme } from '@/composables/useTheme'

const auth = useAuthStore()
const router = useRouter()
const { theme, toggle } = useTheme()

async function logout() {
  await auth.logout()
  await router.push({ name: 'login' })
}
</script>

<template>
  <div class="flex min-h-screen flex-col">
    <header
      v-if="auth.isAuthenticated"
      class="sticky top-0 z-20 border-b border-slate-200 bg-white/80 backdrop-blur dark:border-slate-800 dark:bg-slate-900/80"
    >
      <div class="flex h-12 items-center gap-4 px-4">
        <RouterLink
          to="/"
          class="font-semibold tracking-tight text-indigo-600 dark:text-indigo-400"
        >
          Tandem
        </RouterLink>
        <div class="flex-1" />
        <button
          class="btn-secondary px-2"
          :title="theme === 'dark' ? 'Switch to light mode' : 'Switch to dark mode'"
          @click="toggle"
        >
          {{ theme === 'dark' ? '☀' : '☾' }}
        </button>
        <RouterLink
          :to="{ name: 'account' }"
          class="text-sm text-slate-500 hover:text-slate-700 dark:text-slate-400 dark:hover:text-slate-200"
          title="Change password"
        >
          {{ auth.user?.displayName }}
        </RouterLink>
        <button class="btn-secondary" @click="logout">Log out</button>
      </div>
    </header>
    <main class="flex flex-1 flex-col">
      <RouterView />
    </main>
  </div>
</template>
