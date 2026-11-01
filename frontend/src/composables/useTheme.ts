import { computed, ref, watchEffect } from 'vue'
import { THEME_PREFERENCES, type ThemePreference } from '@/api'

type Theme = 'light' | 'dark'

// Caches the account's default so the right theme shows before the session is loaded
// (and on the login page); the account setting itself lives on the server.
const STORAGE_KEY = 'tandem.theme'

function cachedPreference(): ThemePreference {
  try {
    const stored = localStorage.getItem(STORAGE_KEY)
    return THEME_PREFERENCES.find((p) => p === stored) ?? 'System'
  } catch {
    return 'System'
  }
}

const media = window.matchMedia('(prefers-color-scheme: dark)')
const systemTheme = ref<Theme>(media.matches ? 'dark' : 'light')
media.addEventListener('change', (event) => (systemTheme.value = event.matches ? 'dark' : 'light'))

const preference = ref<ThemePreference>(cachedPreference())
/** Set by the header toggle; lasts until the page is reloaded or the default is applied again. */
const override = ref<Theme | null>(null)

const theme = computed<Theme>(() => {
  if (override.value) return override.value
  if (preference.value === 'System') return systemTheme.value
  return preference.value === 'Dark' ? 'dark' : 'light'
})

watchEffect(() => {
  document.documentElement.classList.toggle('dark', theme.value === 'dark')
})

export function useTheme() {
  /** Applies the account's default theme and drops any temporary toggle. */
  function applyDefault(value: ThemePreference) {
    preference.value = value
    override.value = null
    try {
      localStorage.setItem(STORAGE_KEY, value)
    } catch {
      // Only the cache is lost; the server keeps the setting.
    }
  }

  /** Switches the theme for this page load only. */
  function toggle() {
    override.value = theme.value === 'dark' ? 'light' : 'dark'
  }

  return { theme, applyDefault, toggle }
}
