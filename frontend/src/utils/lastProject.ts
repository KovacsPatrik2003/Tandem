/** Key of the last used project: the default when creating an issue from the shared board. */
const STORAGE_KEY = 'tandem.lastProject'

// Storage can be unavailable (private mode, blocked site data); the app then just doesn't remember.
export function getLastProjectKey(): string | null {
  try {
    return localStorage.getItem(STORAGE_KEY)
  } catch {
    return null
  }
}

export function rememberProject(key: string) {
  try {
    localStorage.setItem(STORAGE_KEY, key)
  } catch {
    // ignore
  }
}

export function forgetProject() {
  try {
    localStorage.removeItem(STORAGE_KEY)
  } catch {
    // ignore
  }
}
