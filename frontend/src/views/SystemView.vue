<script setup lang="ts">
import { computed, ref } from 'vue'
import { servedBy, systemApi } from '@/api'
import { useHeartbeatStore } from '@/stores/heartbeat'

const LOAD_TEST_REQUESTS = 20

const heartbeat = useHeartbeatStore()
const webVersion = import.meta.env.VITE_APP_VERSION ?? 'dev'

const loadTest = ref<{ instance: string; count: number }[]>([])
const loadTestFailures = ref(0)
const loadTesting = ref(false)

async function runLoadTest() {
  loadTesting.value = true
  loadTestFailures.value = 0
  try {
    const results = await Promise.allSettled(
      Array.from({ length: LOAD_TEST_REQUESTS }, () => systemApi.info()),
    )
    const counts = new Map<string, number>()
    for (const result of results) {
      if (result.status === 'fulfilled')
        counts.set(result.value.instance, (counts.get(result.value.instance) ?? 0) + 1)
      else loadTestFailures.value++
    }
    loadTest.value = [...counts]
      .map(([instance, count]) => ({ instance, count }))
      .sort((a, b) => a.instance.localeCompare(b.instance))
  } finally {
    loadTesting.value = false
  }
}

const rows = computed(() => {
  const info = heartbeat.latest
  return [
    { label: 'Web replica (nginx)', value: servedBy.web || '–' },
    { label: 'API replica', value: info?.instance ?? '–' },
    { label: 'Node', value: info?.node ?? '–' },
    { label: 'API version', value: info?.version ?? '–' },
    { label: 'Web version', value: webVersion },
    {
      label: 'API replica started',
      value: info ? new Date(info.startedAt).toLocaleString() : '–',
    },
  ]
})
</script>

<template>
  <div class="mx-auto w-full max-w-4xl space-y-6 p-6">
    <h1 class="text-2xl font-semibold tracking-tight">System</h1>

    <section class="card p-4">
      <h2 class="mb-3 font-medium">Serving replicas</h2>
      <dl class="grid gap-x-6 gap-y-2 text-sm sm:grid-cols-[12rem_1fr]">
        <template v-for="row in rows" :key="row.label">
          <dt class="text-slate-500 dark:text-slate-400">{{ row.label }}</dt>
          <dd class="font-mono">{{ row.value }}</dd>
        </template>
        <dt class="text-slate-500 dark:text-slate-400">Database</dt>
        <dd>
          <span
            v-if="heartbeat.latest"
            :class="
              heartbeat.latest.databaseReachable
                ? 'text-emerald-600 dark:text-emerald-400'
                : 'text-red-600 dark:text-red-400'
            "
          >
            {{ heartbeat.latest.databaseReachable ? 'reachable' : 'unreachable' }}
          </span>
          <span v-else>–</span>
        </dd>
      </dl>
    </section>

    <section class="card space-y-3 p-4">
      <div class="flex items-center justify-between">
        <h2 class="font-medium">Live heartbeat <span class="text-slate-400">(every 2 s)</span></h2>
        <button class="btn-secondary" @click="heartbeat.resetCounters()">Reset</button>
      </div>
      <div class="flex flex-wrap gap-6 text-sm">
        <div>
          <span class="text-slate-500 dark:text-slate-400">Current API replica: </span>
          <span class="font-mono font-semibold">{{ heartbeat.latest?.instance ?? '–' }}</span>
        </div>
        <div>
          <span class="text-slate-500 dark:text-slate-400">Successful: </span>
          <span class="font-semibold">{{ heartbeat.okCount }}</span>
        </div>
        <div>
          <span class="text-slate-500 dark:text-slate-400">Failed: </span>
          <span
            class="font-semibold"
            :class="
              heartbeat.errorCount > 0
                ? 'text-red-600 dark:text-red-400'
                : 'text-emerald-600 dark:text-emerald-400'
            "
          >
            {{ heartbeat.errorCount }}
          </span>
        </div>
      </div>
      <p v-if="heartbeat.lastError" class="text-sm text-red-600 dark:text-red-400">
        Last failure: {{ heartbeat.lastError }}
      </p>
      <div>
        <h3 class="mb-1 text-sm text-slate-500 dark:text-slate-400">Replica switches</h3>
        <p v-if="heartbeat.switches.length === 0" class="text-sm text-slate-400">None yet.</p>
        <ul v-else class="space-y-0.5 font-mono text-xs">
          <li v-for="item in heartbeat.switches" :key="item.at.getTime()">
            {{ item.at.toLocaleTimeString() }} · {{ item.from }} → {{ item.to }}
          </li>
        </ul>
      </div>
    </section>

    <section class="card space-y-3 p-4">
      <div class="flex items-center justify-between">
        <h2 class="font-medium">Load balancing test</h2>
        <button class="btn-primary" :disabled="loadTesting" @click="runLoadTest">
          Send {{ LOAD_TEST_REQUESTS }} requests
        </button>
      </div>
      <p class="text-sm text-slate-500 dark:text-slate-400">
        Every API replica that answers shows up here; after scaling the API to 3 replicas a third
        one appears.
      </p>
      <table v-if="loadTest.length" class="w-full text-sm">
        <thead>
          <tr class="text-left text-slate-500 dark:text-slate-400">
            <th class="py-1 font-normal">API replica</th>
            <th class="py-1 text-right font-normal">Requests</th>
          </tr>
        </thead>
        <tbody>
          <tr
            v-for="row in loadTest"
            :key="row.instance"
            class="border-t border-slate-100 dark:border-slate-800"
          >
            <td class="py-1 font-mono">{{ row.instance }}</td>
            <td class="py-1 text-right">{{ row.count }}</td>
          </tr>
        </tbody>
      </table>
      <p v-if="loadTestFailures" class="text-sm text-red-600 dark:text-red-400">
        {{ loadTestFailures }} request(s) failed.
      </p>
    </section>
  </div>
</template>
