<script setup lang="ts">
import { computed } from 'vue'
import { marked } from 'marked'
import DOMPurify from 'dompurify'

const props = defineProps<{ source: string | null }>()

// Markdown is user content: always sanitize the generated HTML before rendering it.
const html = computed(() =>
  DOMPurify.sanitize(marked.parse(props.source ?? '', { async: false, gfm: true, breaks: true })),
)
</script>

<template>
  <!-- eslint-disable-next-line vue/no-v-html -- sanitized with DOMPurify above -->
  <div class="markdown" v-html="html" />
</template>
