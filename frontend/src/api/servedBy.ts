import { reactive } from 'vue'

/** Which web (nginx) and API replica answered the latest request, from the X-Served-By* response headers. */
export const servedBy = reactive({ web: '', api: '' })

export function recordServedBy(headers: Headers) {
  servedBy.web = headers.get('X-Served-By-Web') ?? servedBy.web
  servedBy.api = headers.get('X-Served-By') ?? servedBy.api
}
