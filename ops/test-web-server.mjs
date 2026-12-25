// Checks ops/Caddyfile with a real Caddy (https://caddyserver.com) and a small program that plays the application:
//
//   node ops/test-web-server.mjs [caddy]
//
// It needs web/dist, so run "npm run build" in web/ before.
import { spawn } from 'node:child_process'
import { createServer, request } from 'node:http'
import { once } from 'node:events'
import { mkdtempSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

const [caddy = 'caddy'] = process.argv.slice(2)
const path = (name) => new URL(name, import.meta.url).pathname
const home = mkdtempSync(join(tmpdir(), 'anyshop-web-'))

/** What the application does with a question about a page. */
let answer = (_, response) => response.end('<title>Lamp &amp; more</title>')
const asked = []
const app = createServer((question, response) => {
  asked.push(question)
  if (question.url.startsWith('/api/web-shop/head')) return answer(question, response)
  response.end(question.url === '/api/web-shop/robots.txt' ? 'User-agent: *' : 'the application')
})
app.listen(0, '127.0.0.1')
await once(app, 'listening')
const site = 'http://localhost:5189'
const server = spawn(caddy, ['run', '--config', path('Caddyfile'), '--adapter', 'caddyfile'], {
  stdio: ['ignore', 'ignore', 'inherit'],
  env: { ...process.env, SHOP_ADDRESS: site, WEB_FILES: path('../web/dist'), API_ADDRESS: `127.0.0.1:${app.address().port}`, XDG_DATA_HOME: home, XDG_CONFIG_HOME: home },
})

const get = (address, headers = {}) =>
  new Promise((done, fail) => {
    const question = request(`${site}${address}`, { headers }, (response) => {
      let body = ''
      response.on('data', (part) => (body += part)).on('end', () => done({ status: response.statusCode, headers: response.headers, body }))
    })
    question.setTimeout(10_000, () => question.destroy(new Error(`${address} took too long.`)))
    question.on('error', fail).end()
  })

let failures = 0
function check(what, isRight, found) {
  if (!isRight) failures++
  console.log(`${isRight ? 'ok    ' : 'WRONG '} ${what}${isRight ? '' : `: ${JSON.stringify(found)}`}`)
}
const isFilled = (r) => r.status === 200 && r.body.includes('<title>Lamp &amp; more</title>') && r.body.includes('id="root"') && !r.body.includes('<!--{')
const isPlain = (r) => r.status === 200 && r.body.includes('id="root"') && !r.headers.etag && !r.headers['last-modified'] && Boolean(r.headers['content-security-policy'])

try {
  for (let i = 0; ; i++) {
    if (await get('/').then(() => true, () => false)) break
    if (server.exitCode !== null || i === 50) throw new Error('Caddy did not start.')
    await new Promise((done) => setTimeout(done, 200))
  }

  const page = await get('/product/lamp?a=1&b=%22', { 'X-Page-Visitor': '198.51.100.7' })
  check('a page has its title', isFilled(page), page)
  const question = asked.findLast((q) => q.url.startsWith('/api/web-shop/head'))
  check('the application hears the whole address', new URL(question.url, site).searchParams.get('address') === '/product/lamp?a=1&b=%22', question.url)
  check('and who asks, whatever the visitor claims', ['127.0.0.1', '::1'].includes(question.headers['x-page-visitor']), question.headers)
  const part = await get('/product/lamp', { Range: 'bytes=0-524287' })
  check('a crawler that asks for a part gets everything', isFilled(part) && !part.headers['content-range'], part.headers)
  const later = await get('/', { 'If-Modified-Since': new Date(Date.now() + 86_400_000).toUTCString(), 'If-None-Match': '*' })
  check('a page never says that it has not changed', isFilled(later), later.status)
  const robots = await get('/robots.txt')
  check('robots.txt comes from the application', robots.body === 'User-agent: *', robots)
  const admin = await get('/admin/')
  check('the application for the staff opens', admin.status === 200 && !admin.body.includes('Lamp'), admin.status)

  answer = (_, response) => response.writeHead(429).end('too many')
  const refused = await get('/product/lamp')
  check('a page opens if the application refuses', isPlain(refused), refused)
  answer = () => {}
  const start = Date.now()
  const slow = await get('/product/lamp').catch((e) => e.message)
  check('a page opens if the application takes too long', typeof slow === 'object' && isPlain(slow) && Date.now() - start < 5000, slow)
  app.close()
  app.closeAllConnections()
  const alone = await get('/product/lamp')
  check('a page opens without the application', isPlain(alone), alone)
  const gone = await get('/robots.txt')
  check('robots.txt does not pretend to work without it', gone.status === 502, gone.status)
} finally {
  app.close()
  app.closeAllConnections()
  server.kill()
  if (server.exitCode === null) await once(server, 'exit')
  rmSync(home, { recursive: true, force: true })
}
process.exit(failures ? 1 : 0)
