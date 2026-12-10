<script setup lang="ts">
import { watch } from 'vue'
import { RouterLink, RouterView, useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { useTheme } from '@/composables/useTheme'
import AppSidebar from '@/components/AppSidebar.vue'
import { useHeartbeatStore } from '@/stores/heartbeat'

const auth = useAuthStore()
const heartbeat = useHeartbeatStore()
const router = useRouter()
const { theme, applyDefault, toggle } = useTheme()

// The account's default theme wins on every session load, login and settings change.
watch(
  () => auth.user,
  (user) => {
    if (user) applyDefault(user.theme)
  },
  { immediate: true },
)

watch(
  () => auth.isAuthenticated,
  (authenticated) => (authenticated ? heartbeat.start() : heartbeat.stop()),
  { immediate: true },
)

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
          class="text-xl font-semibold tracking-tight text-indigo-600 dark:text-indigo-400"
        >
          Tandem
        </RouterLink>
        <div class="flex-1" />
        <RouterLink
          :to="{ name: 'account' }"
          class="text-sm text-slate-500 hover:text-slate-700 dark:text-slate-400 dark:hover:text-slate-200"
          title="Account settings"
        >
          {{ auth.user?.displayName }}
        </RouterLink>
        <button
          class="btn-secondary px-2"
          :title="`Switch to ${theme === 'dark' ? 'light' : 'dark'} mode until reload (default: Account settings)`"
          @click="toggle"
        >
          <svg
            class="size-5"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            stroke-width="2"
            stroke-linecap="round"
            stroke-linejoin="round"
            aria-hidden="true"
          >
            <template v-if="theme === 'dark'">
              <circle cx="12" cy="12" r="4" />
              <path
                d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M6.34 17.66l-1.41 1.41M19.07 4.93l-1.41 1.41"
              />
            </template>
            <path v-else d="M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9z" />
          </svg>
        </button>
        <button class="btn-secondary" @click="logout">Log out</button>
      </div>
    </header>
    <div class="flex flex-1">
      <AppSidebar v-if="auth.isAuthenticated" />
      <main class="flex min-w-0 flex-1 flex-col">
        <RouterView />
      </main>
    </div>
  </div>
</template>
