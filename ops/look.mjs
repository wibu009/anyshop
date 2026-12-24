// Takes pictures of a draft, so an AI worker without a browser of its own can see what it designs. It opens only links to
// a draft of this shop, and nothing else, whatever somebody wrote into a page.
//
//   ANYSHOP_WEB=https://shop.example node ops/look.mjs "<the address in look>" <folder>
//
// It needs Playwright, which web/ has: run "npm ci" and "npx playwright install chromium" there once.
import { createRequire } from 'node:module'
import { mkdirSync } from 'node:fs'
import { join } from 'node:path'

const { chromium } = createRequire(new URL('../web/package.json', import.meta.url))('@playwright/test')
const [address, folder = '.'] = process.argv.slice(2)
const shop = new URL(process.env.ANYSHOP_WEB ?? 'http://localhost:5173').origin
const wanted = URL.canParse(address ?? '') ? new URL(address) : undefined
if (wanted?.origin !== shop || !/^#look=[\w.-]+$/.test(wanted.hash)) {
  console.error(`This is not a link to a draft of ${shop}.`)
  process.exit(2)
}

mkdirSync(folder, { recursive: true })
const browser = await chromium.launch()
try {
  for (const [name, width, height] of [['computer', 1280, 800], ['phone', 390, 844]]) {
    const page = await browser.newPage({ viewport: { width, height }, reducedMotion: 'reduce' })
    await page.goto(wanted.href, { waitUntil: 'networkidle' })
    // Pictures further down load only when somebody gets there.
    await page.evaluate(async () => {
      for (let y = 0; y < document.body.scrollHeight; y += 600) {
        window.scrollTo(0, y)
        await new Promise((done) => setTimeout(done, 100))
      }
      window.scrollTo(0, 0)
    })
    await page.waitForLoadState('networkidle')
    const file = join(folder, `${name}.png`)
    await page.screenshot({ path: file, fullPage: true })
    // What a picture hides easily: a page that is wider than the screen.
    const extra = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)
    console.log(`${file}${extra > 0 ? ` (the page is ${extra} pixels too wide)` : ''}`)
    await page.close()
  }
} finally {
  await browser.close()
}
