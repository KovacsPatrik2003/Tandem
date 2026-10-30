<script setup lang="ts">
import { ref } from 'vue'
import { ApiError, authApi } from '@/api'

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
  <div class="flex flex-1 items-start justify-center p-4">
    <form class="card w-full max-w-sm space-y-4 p-6" @submit.prevent="submit">
      <h1 class="text-xl font-semibold tracking-tight">Change password</h1>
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
