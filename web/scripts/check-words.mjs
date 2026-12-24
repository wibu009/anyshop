// Every text that people see has a translation, and every translation still belongs to a text. Part of "npm run lint".
import { globSync, readFileSync } from 'node:fs'

const here = new URL('../', import.meta.url)
const read = (path) => readFileSync(new URL(path, here), 'utf8')
const holes = (text) => [...text.matchAll(/\{\w+\}/g)].map(([hole]) => hole).toSorted().join()
const problems = []

function check(file, texts, isWhole) {
  const words = JSON.parse(read(file))
  for (const [text, place] of texts) if (!(text in words)) problems.push(`${file}: ${JSON.stringify(text)} is missing (${place})`)
  for (const [text, translation] of Object.entries(words)) {
    if (holes(text) !== holes(translation)) problems.push(`${file}: ${JSON.stringify(text)} has other places in its translation`)
    if (isWhole && !texts.has(text)) problems.push(`${file}: ${JSON.stringify(text)} is not used any more`)
  }
}

// The web app writes t('English text') with a plain text, never with a variable.
const own = new Map()
for (const path of globSync('src/**/*.{ts,tsx}', { cwd: here })) {
  for (const [, text] of read(path).matchAll(/(?<![\w.])t\('((?:[^'\\]|\\.)*)'/g)) own.set(text.replace(/\\n/g, '\n').replace(/\\(.)/g, '$1'), path)
}

/** Refusals of the server. A person has to understand them, so none may be forgotten. */
const refusals = new Map()
for (const path of globSync('../src/**/*.cs', { cwd: here })) {
  if (/[\\/](obj|bin|Migrations)[\\/]|AiWorker|DesignWork|DraftEditor|ItemPath|SuggestReorder/.test(path)) continue
  const code = read(path)
  for (const { index } of code.matchAll(/\b(?:Error\.(?:Conflict|Invalid|NotFound|Forbidden|InvalidField)|\w*[cC]hecks\.(?:That|Fail))\(/g)) {
    const call = code.slice(index, code.indexOf(';', index))
    // The message is the last text of the call.
    const text = [...call.matchAll(/(\$?)"((?:[^"\\]|\\.)*)"/g)].at(-1)
    if (!text || !/^[A-Z].* .*\.$/.test(text[2]) || /\{[^}]*["(]/.test(text[2])) continue
    let n = 0
    const message = text[1] ? text[2].replace(/\{[^{}]+\}/g, () => `{${n++}}`) : text[2]
    refusals.set(message.replace(/\\"/g, '"'), path)
  }
}

for (const path of globSync('src/shared/i18n/*.json', { cwd: here })) check(path, path.endsWith('.server.json') ? refusals : own, !path.endsWith('.server.json'))
if (problems.length > 0) {
  console.error(problems.join('\n'))
  process.exit(1)
}
console.log(`${own.size} texts and ${refusals.size} refusals of the server have all translations.`)
