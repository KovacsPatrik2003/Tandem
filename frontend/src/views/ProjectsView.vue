<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'

const auth = useAuthStore()
</script>

<template>
  <div class="mx-auto w-full max-w-4xl p-6">
    <h1 class="text-2xl font-semibold tracking-tight">Welcome, {{ auth.user?.displayName }}</h1>
  </div>
</template>
