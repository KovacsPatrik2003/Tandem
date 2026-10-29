import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { ApiError, authApi, type CurrentUser } from '@/api'

export const useAuthStore = defineStore('auth', () => {
  const user = ref<CurrentUser | null>(null)
  const initialized = ref(false)
  const isAuthenticated = computed(() => user.value !== null)

  /** Loads the session once per page load; a 401 simply means "not logged in". */
  async function init() {
    if (initialized.value) return
    try {
      user.value = await authApi.me()
    } catch (error) {
      if (!(error instanceof ApiError && error.status === 401)) throw error
      user.value = null
    } finally {
      initialized.value = true
    }
  }

  async function login(email: string, password: string) {
    user.value = await authApi.login(email, password)
  }

  async function logout() {
    await authApi.logout()
    user.value = null
  }

  /** Called when any API request returns 401 (expired session). */
  function clear() {
    user.value = null
  }

  return { user, initialized, isAuthenticated, init, login, logout, clear }
})
