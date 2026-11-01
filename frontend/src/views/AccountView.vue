<script setup lang="ts">
import { ref, watch } from 'vue'
import { ApiError, authApi, THEME_PREFERENCES, type ThemePreference } from '@/api'
import { useAuthStore } from '@/stores/auth'

const auth = useAuthStore()

// --- appearance ---
const selectedTheme = ref<ThemePreference>(auth.user?.theme ?? 'System')
const savingTheme = ref(false)
const themeSaved = ref(false)
const themeError = ref<string | null>(null)

watch(
  () => auth.user?.theme,
  (theme) => {
    if (theme) selectedTheme.value = theme
  },
)

async function saveTheme() {
  themeError.value = null
  themeSaved.value = false
  savingTheme.value = true
  try {
    await auth.updatePreferences(selectedTheme.value)
    themeSaved.value = true
  } catch (e) {
    // Put the radio back on the saved value.
    selectedTheme.value = auth.user?.theme ?? 'System'
    themeError.value = e instanceof ApiError ? e.messages.join(' ') : 'Saving the theme failed.'
  } finally {
    savingTheme.value = false
  }
}

// --- password ---
const currentPassword = ref('')
const newPassword = ref('')
const confirmPassword = ref('')
const error = ref<string | null>(null)
const success = ref(false)
const submitting = ref(false)

async function submit() {
  error.value = null
  success.value = false
  if (newPassword.value !== confirmPassword.value) {
    error.value = 'The new passwords do not match.'
    return
  }
  submitting.value = true
  try {
    await authApi.changePassword(currentPassword.value, newPassword.value)
    success.value = true
    currentPassword.value = ''
    newPassword.value = ''
    confirmPassword.value = ''
  } catch (e) {
    error.value = e instanceof ApiError ? e.messages.join(' ') : 'Changing the password failed.'
  } finally {
    submitting.value = false
  }
}
</script>

<template>
  <div class="mx-auto w-full max-w-xl space-y-6 p-6">
    <h1 class="text-2xl font-semibold tracking-tight">Account settings</h1>

    <section class="card space-y-4 p-6" aria-labelledby="appearance-heading">
      <div class="space-y-1">
        <h2 id="appearance-heading" class="text-lg font-semibold tracking-tight">Appearance</h2>
        <p class="text-sm text-slate-500 dark:text-slate-400">
          Default theme for your account, on every device. System follows your operating system. The
          ☀/☾ button in the top bar only switches until the page is reloaded.
        </p>
      </div>
      <div
        role="radiogroup"
        aria-labelledby="appearance-heading"
        class="inline-flex rounded-md border border-slate-300 p-0.5 dark:border-slate-700"
      >
        <label v-for="option in THEME_PREFERENCES" :key="option" class="cursor-pointer">
          <input
            v-model="selectedTheme"
            type="radio"
            name="theme"
            :value="option"
            class="peer sr-only"
            :disabled="savingTheme"
            @change="saveTheme"
          />
          <span
            class="block rounded px-4 py-1.5 text-sm font-medium text-slate-600 peer-checked:bg-indigo-600 peer-checked:text-white peer-focus-visible:ring-2 peer-focus-visible:ring-indigo-500 hover:text-slate-900 peer-checked:hover:text-white dark:text-slate-300 dark:hover:text-slate-100"
          >
            {{ option }}
          </span>
        </label>
      </div>
      <p v-if="themeError" class="text-sm text-red-600 dark:text-red-400" role="alert">
        {{ themeError }}
      </p>
      <p v-else-if="themeSaved" class="text-sm text-green-600 dark:text-green-400" role="status">
        Saved.
      </p>
    </section>

    <form class="card space-y-4 p-6" @submit.prevent="submit">
      <h2 class="text-lg font-semibold tracking-tight">Change password</h2>
      <div>
        <label class="label" for="current-password">Current password</label>
        <input
          id="current-password"
          v-model="currentPassword"
          class="input"
          type="password"
          autocomplete="current-password"
          required
        />
      </div>
      <div>
        <label class="label" for="new-password">New password</label>
        <input
          id="new-password"
          v-model="newPassword"
          class="input"
          type="password"
          autocomplete="new-password"
          minlength="8"
          required
        />
      </div>
      <div>
        <label class="label" for="confirm-password">Confirm new password</label>
        <input
          id="confirm-password"
          v-model="confirmPassword"
          class="input"
          type="password"
          autocomplete="new-password"
          required
        />
      </div>
      <p v-if="error" class="text-sm text-red-600 dark:text-red-400" role="alert">{{ error }}</p>
      <p v-if="success" class="text-sm text-green-600 dark:text-green-400" role="status">
        Password changed.
      </p>
      <button class="btn-primary w-full" type="submit" :disabled="submitting">
        {{ submitting ? 'Saving…' : 'Change password' }}
      </button>
    </form>
  </div>
</template>
