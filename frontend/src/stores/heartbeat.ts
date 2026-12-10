import { defineStore } from 'pinia'
import { ref } from 'vue'
import { ApiError, systemApi, type SystemInfo } from '@/api'

const INTERVAL_MS = 2000
const MAX_SWITCHES = 20

export interface ReplicaSwitch {
  at: Date
  from: string
  to: string
}

/**
 * Pings the API every two seconds while logged in, so stopping a replica is visible live: the instance changes,
 * the switch is listed, and failed pings are counted (expected: zero).
 */
export const useHeartbeatStore = defineStore('heartbeat', () => {
  const latest = ref<SystemInfo | null>(null)
  const okCount = ref(0)
  const errorCount = ref(0)
  const lastError = ref<string | null>(null)
  const switches = ref<ReplicaSwitch[]>([])
  let timer: ReturnType<typeof setInterval> | undefined
  let inFlight = false

  async function tick() {
    if (inFlight) return
    inFlight = true
    try {
      const info = await systemApi.info()
      const previous = latest.value?.instance
      if (previous && previous !== info.instance) {
        switches.value = [
          { at: new Date(), from: previous, to: info.instance },
          ...switches.value,
        ].slice(0, MAX_SWITCHES)
      }
      latest.value = info
      okCount.value++
    } catch (error) {
      // 401 is a logout, handled by the app; everything else is a failure the user would have seen.
      if (error instanceof ApiError && error.status === 401) return
      errorCount.value++
      lastError.value = `${new Date().toLocaleTimeString()}: ${error instanceof Error ? error.message : String(error)}`
    } finally {
      inFlight = false
    }
  }

  function start() {
    if (timer) return
    void tick()
    timer = setInterval(tick, INTERVAL_MS)
  }

  function stop() {
    clearInterval(timer)
    timer = undefined
  }

  function resetCounters() {
    okCount.value = 0
    errorCount.value = 0
    lastError.value = null
    switches.value = []
  }

  return { latest, okCount, errorCount, lastError, switches, start, stop, resetCounters }
})
