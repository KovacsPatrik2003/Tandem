/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Image version, set by the APP_VERSION Docker build argument. */
  readonly VITE_APP_VERSION?: string
}
