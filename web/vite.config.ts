import { readFileSync } from 'node:fs'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

const proxy = { '/api': process.env.ANYSHOP_API ?? 'http://localhost:5080' }

/** What the web server of a real shop allows a page to do. The browser checks run with it. */
const headers = Object.fromEntries(
  [...readFileSync(new URL('../ops/Caddyfile', import.meta.url), 'utf8').matchAll(/^\t\t([A-Z][\w-]+) "(.+)"$/gm)].map(([, name, value]) => [name!, value!]),
)
if (!headers['Content-Security-Policy']) throw new Error('ops/Caddyfile has no Content-Security-Policy.')

export default defineConfig({
  plugins: [react()],
  // Two applications: the web shop for customers at /, and the one for people who work in the shop at /admin/.
  build: { rolldownOptions: { input: ['index.html', 'admin/index.html'] } },
  server: { port: 5173, strictPort: true, proxy },
  preview: { strictPort: true, proxy, headers },
})
