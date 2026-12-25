import { readFileSync } from 'node:fs'
import react from '@vitejs/plugin-react'
import { defineConfig, type Plugin } from 'vite'

const api = process.env.ANYSHOP_API ?? 'http://localhost:5080'
const proxy = {
  '/api': api,
  '^/(robots.txt|sitemap.xml)$': { target: api, rewrite: (path: string) => `/api/web-shop${path}` },
}

/** What the web server of a real shop allows a page to do. The browser checks run with it. */
const headers = Object.fromEntries(
  [...readFileSync(new URL('../ops/Caddyfile', import.meta.url), 'utf8').matchAll(/^\t\t([A-Z][\w-]+) "(.+)"$/gm)].map(([, name, value]) => [name!, value!]),
)
if (!headers['Content-Security-Policy']) throw new Error('ops/Caddyfile has no Content-Security-Policy.')

/** Does what the web server of a real shop does with the document of the web shop, see ops/Caddyfile. */
function pageHead(): Plugin {
  const fill = async (html: string, address: string) => {
    const head = await fetch(`${api}/api/web-shop/head?address=${encodeURIComponent(address)}`).then((r) => (r.ok ? r.text() : ''), () => '')
    return html.replace(/<!--\{.*?\}-->/, () => head)
  }
  return {
    name: 'page-head',
    transformIndexHtml: (html, { server, originalUrl }) => (server && originalUrl ? fill(html, originalUrl) : html),
    configurePreviewServer: (server) => {
      const html = () => readFileSync(new URL('./dist/index.html', import.meta.url), 'utf8')
      server.middlewares.use((request, response, next) => {
        const address = request.url ?? '/'
        if (request.method !== 'GET' || !request.headers.accept?.includes('text/html') || /^\/(api|admin|assets)(\/|$)|\.\w+$/.test(address.split('?')[0]!)) return next()
        void fill(html(), address).then((page) => {
          for (const [name, value] of Object.entries(headers)) response.setHeader(name, value)
          response.setHeader('Content-Type', 'text/html; charset=utf-8')
          response.end(page)
        }, next)
      })
    },
  }
}

export default defineConfig({
  plugins: [react(), pageHead()],
  // Two applications: the web shop for customers at /, and the one for people who work in the shop at /admin/.
  build: { rolldownOptions: { input: ['index.html', 'admin/index.html'] } },
  server: { port: 5173, strictPort: true, proxy },
  preview: { strictPort: true, proxy, headers },
})
