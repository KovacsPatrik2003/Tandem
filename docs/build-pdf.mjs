// Renders docs/dokumentacio.md to docs/dokumentacio.pdf: Markdown -> HTML (marked, from frontend/node_modules),
// Mermaid diagrams rendered in the page, then printed by headless Chrome.
//   cd frontend && npm ci && cd .. && node docs/build-pdf.mjs
// CHROME=/path/to/chrome overrides the browser.
import { execFileSync } from 'node:child_process'
import { readFileSync, writeFileSync, existsSync } from 'node:fs'
import { createRequire } from 'node:module'
import { dirname, join } from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'

const docs = dirname(fileURLToPath(import.meta.url))
const require = createRequire(join(docs, '../frontend/package.json'))
const { marked } = require('marked')

const source = readFileSync(join(docs, 'dokumentacio.md'), 'utf8')
const [, frontMatter = '', body = source] = source.match(/^---\n([\s\S]*?)\n---\n([\s\S]*)$/) ?? []
const meta = Object.fromEntries(
  frontMatter
    .split('\n')
    .map((line) => line.match(/^(\w+):\s*"?(.*?)"?$/))
    .filter(Boolean)
    .map((m) => [m[1], m[2]]),
)

const renderer = new marked.Renderer()
const defaultCode = renderer.code.bind(renderer)
renderer.code = (token) =>
  token.lang === 'mermaid' ? `<pre class="mermaid">${token.text}</pre>` : defaultCode(token)

const html = `<!DOCTYPE html>
<html lang="${meta.lang ?? 'hu'}">
<head>
<meta charset="utf-8">
<title>${meta.title ?? ''}</title>
<style>
  @page { size: A4; margin: 18mm 16mm; }
  body { font: 10.5pt/1.5 -apple-system, "Segoe UI", Helvetica, Arial, sans-serif; color: #1e293b; }
  h1 { font-size: 15pt; color: #312e81; border-bottom: 1px solid #c7d2fe; padding-bottom: 2pt; margin-top: 16pt; }
  h2 { font-size: 12pt; color: #312e81; }
  .title { font-size: 20pt; font-weight: 700; color: #312e81; margin: 0; }
  .subtitle { color: #64748b; margin: 2pt 0 14pt; }
  table { border-collapse: collapse; width: 100%; font-size: 9pt; margin: 6pt 0; }
  th, td { border: 1px solid #cbd5e1; padding: 3pt 5pt; text-align: left; vertical-align: top; }
  th { background: #eef2ff; }
  code { font: 8.8pt Menlo, Consolas, monospace; background: #f1f5f9; padding: 0 2pt; border-radius: 2pt; }
  pre { background: #f8fafc; border: 1px solid #e2e8f0; padding: 6pt; overflow-x: auto; page-break-inside: avoid; }
  pre code { background: none; padding: 0; }
  pre.mermaid { background: none; border: none; text-align: center; }
  tr, img, pre.mermaid { page-break-inside: avoid; }
  a { color: #4338ca; text-decoration: none; }
</style>
</head>
<body>
<p class="title">${meta.title ?? ''}</p>
<p class="subtitle">${meta.subtitle ?? ''}</p>
${marked.parse(body, { renderer })}
<script type="module">
  import mermaid from 'https://cdn.jsdelivr.net/npm/mermaid@11/dist/mermaid.esm.min.mjs'
  mermaid.initialize({ startOnLoad: false, theme: 'neutral' })
  await mermaid.run()
  document.body.dataset.ready = 'true'
</script>
</body>
</html>`

const htmlPath = join(docs, 'dokumentacio.html')
writeFileSync(htmlPath, html)

const chrome =
  process.env.CHROME ??
  ['/Applications/Google Chrome.app/Contents/MacOS/Google Chrome', '/usr/bin/google-chrome', '/usr/bin/chromium']
    .find(existsSync)
if (!chrome) throw new Error('Chrome not found: set CHROME')

execFileSync(chrome, [
  '--headless',
  '--disable-gpu',
  '--no-pdf-header-footer',
  '--virtual-time-budget=15000',
  `--print-to-pdf=${join(docs, 'dokumentacio.pdf')}`,
  pathToFileURL(htmlPath).href,
], { stdio: 'inherit' })
console.log('docs/dokumentacio.pdf written')
