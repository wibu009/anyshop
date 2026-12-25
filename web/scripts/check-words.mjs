// Every text that people see goes through t(), has a translation, and every translation still belongs to a text.
// Part of "npm run lint".
import { globSync, readFileSync } from 'node:fs'
import { parseAst } from 'rolldown/parseAst'

const here = new URL('../', import.meta.url)
const read = (path) => readFileSync(new URL(path, here), 'utf8')
const holes = (text) => [...new Set([...text.matchAll(/\{=?(\w+)\}/g)].map(([, name]) => name))].toSorted().join()
const problems = []

/** Names that are the same in every language, and signs. */
const isName = (text) => !/\p{L}{2,}/u.test(text) || /^(AnyShop|SKU|VND|Codex|Cursor|Claude Code|VS Code|LM Studio|Ctrl|px)$|^https?:/.test(text.trim())
const shownAttributes = new Set(['label', 'placeholder', 'title', 'aria-label', 'alt', 'hint', 'note', 'what'])

const own = new Map()
for (const path of globSync('src/**/*.{ts,tsx}', { cwd: here })) {
  const code = read(path)
  const lineOf = (node) => `${path}:${code.slice(0, node.start).split('\n').length}`
  const complain = (node, why) => problems.push(`${lineOf(node)} ${why}: ${code.slice(node.start, node.end).trim().slice(0, 80)}`)
  const isShown = (node) => (node?.type === 'Literal' && typeof node.value === 'string' && !isName(node.value)) || (node?.type === 'TemplateLiteral' && node.quasis.some((q) => /\p{L}{3,}/u.test(q.value.cooked)))
  // What an expression in a page can show: both sides of a condition, but not the condition.
  const shown = (node) =>
    node?.type === 'ConditionalExpression' ? [...shown(node.consequent), ...shown(node.alternate)]
    : node?.type === 'LogicalExpression' ? shown(node.right)
    : node?.type === 'ParenthesizedExpression' ? shown(node.expression)
    : isShown(node) ? [node] : []
  const visit = (node) => {
    if (!node || typeof node !== 'object') return
    if (Array.isArray(node)) return node.forEach(visit)
    if (node.type === 'JSXElement' && ['code', 'pre'].includes(node.openingElement.name.name)) return
    if (node.type === 'JSXElement' && node.openingElement.name.name === 'option' && !node.openingElement.attributes.some((a) => a.name?.name === 'value') && /(?<!\w)(t|say)\(/.test(code.slice(node.start, node.end))) complain(node, 'An option without a value sends its translated text')
    if (node.type === 'JSXText' && !isName(node.value)) complain(node, 'is not in t()')
    if (node.type === 'JSXElement' || node.type === 'JSXFragment') node.children.filter((c) => c.type === 'JSXExpressionContainer').flatMap((c) => shown(c.expression)).forEach((e) => complain(e, 'is not in t()'))
    if (node.type === 'JSXAttribute' && shownAttributes.has(node.name.name)) (node.value?.type === 'JSXExpressionContainer' ? shown(node.value.expression) : isShown(node.value) ? [node.value] : []).forEach((e) => complain(e, 'is not in t()'))
    if (node.type === 'CallExpression' && node.callee.name === 't' && !path.includes('i18n/say')) {
      const [text] = node.arguments
      if (text?.type === 'Literal' && typeof text.value === 'string') own.set(text.value, lineOf(node))
      else complain(node, 't() needs a plain text')
    }
    if (node.type === 'CallExpression' && node.callee.name === 'useSafeSubmit' && /(?<!\w)(t|say)\(/.test(code.slice(node.arguments[0].start, node.arguments[0].end))) complain(node, 'The name of a request must not depend on the language')
    for (const [key, value] of Object.entries(node)) if (key !== 'start' && key !== 'end') visit(value)
  }
  visit(parseAst(code, { lang: path.endsWith('x') ? 'tsx' : 'ts' }, path).body)
}
own.set('and', 'src/shared/i18n/say.ts')

/** The texts in a piece of C#, with {0} for every hole. The texts inside of holes come first. */
function textsOf(code) {
  const texts = []
  const readText = (at, isOpen) => {
    let text = ''
    let n = 0
    for (let i = at; i < code.length; i++) {
      if (code[i] === '\\') text += code[++i]
      else if (code[i] === '"') return { end: i + 1, text }
      else if (isOpen && code[i] === '{' && code[i + 1] !== '{') {
        i = readHole(i + 1) - 1
        text += `{${n++}}`
      } else text += code[i]
    }
    return { end: code.length, text }
  }
  const readHole = (at) => {
    let depth = 0
    for (let i = at; i < code.length; i++) {
      if (code[i] === '"') i = (readText(i + 1, code[i - 1] === '$').end) - 1
      else if ('([{'.includes(code[i])) depth++
      else if (code[i] === '}' && depth === 0) return i + 1
      else if (')]}'.includes(code[i])) depth--
    }
    return code.length
  }
  for (let i = 0; i < code.length; i++) {
    if (code[i] === "'") i += code[i + 1] === '\\' ? 3 : 2
    else if (code[i] === '"') {
      const { end, text } = readText(i + 1, code[i - 1] === '$')
      const joins = /^\s*\+\s*\$?"/.exec(code.slice(end))
      texts.push({ text, joins: Boolean(joins) })
      i = end - 1
    }
  }
  // "a" + "b" is one text.
  const whole = []
  for (let i = 0; i < texts.length; i++) {
    let { text } = texts[i]
    while (texts[i].joins && texts[i + 1]) text += texts[++i].text
    let n = 0
    whole.push(text.replace(/\{\d+\}/g, () => `{${n++}}`))
  }
  return whole
}

/** Refusals of the server. A person has to understand them, so none may be forgotten. What only an AI gets is not one of them. */
const refusals = new Map()
for (const path of globSync('../src/**/*.cs', { cwd: here })) {
  if (/[\\/](obj|bin|Migrations)[\\/]|AiWorker|DesignWork|DraftEditor|ItemPath|SuggestReorder/.test(path)) continue
  const code = read(path)
  for (const { index } of code.matchAll(/\b(?:Error\.(?:Conflict|Invalid|NotFound|Forbidden|InvalidField)|\w*[cC]hecks\.(?:That|Fail)|problems\.Add)\(/g)) {
    const message = textsOf(code.slice(index, code.indexOf(';\n', index))).at(-1)
    if (message && / /.test(message) && /[.!?]$/.test(message)) refusals.set(message, path)
  }
}

/** The sample texts of ready shops and pages. Somebody who begins with one gets them in the own language. */
const samples = new Map()
const codes = new Set(/new Set\(\s*'([^']+)'/.exec(read('src/features/configuration/starter.ts'))[1].split(' '))
const collect = (value, path) => {
  if (typeof value === 'string' && /[a-z]{2}/i.test(value)) samples.set(value, path)
  else if (value && typeof value === 'object') for (const [key, part] of Object.entries(value)) if (!codes.has(key)) collect(part, path)
}
for (const path of globSync('../src/Modules/Configuration/*/Presets/*.preset.json', { cwd: here })) for (const change of JSON.parse(read(path)).changes) if (change.section !== 'theme') collect(change.value, path)

/** The words of the messages to customers. */
const mailCode = read('../src/Modules/Orders/AnyShop.Modules.Orders.Application/Online/Messages/MailText.cs')
const mails = new Map(textsOf(mailCode.slice(mailCode.indexOf(' English ='), mailCode.indexOf('IEnumerable<string> All'))).map((text) => [text, 'MailText.cs']))

for (const file of globSync('src/shared/i18n/*.json', { cwd: here })) {
  if (file.endsWith('.starter.json')) {
    const words = JSON.parse(read(file))
    for (const [text, place] of samples) if (!(text in words)) problems.push(`${file}: ${JSON.stringify(text)} is missing (${place})`)
    for (const text of Object.keys(words)) if (!samples.has(text)) problems.push(`${file}: ${JSON.stringify(text)} is not used any more`)
    continue
  }
  const words = JSON.parse(read(file))
  const isServer = file.endsWith('.server.json')
  const texts = isServer ? refusals : file.endsWith('.mail.json') ? mails : own
  for (const [text, place] of texts) if (!(text in words)) problems.push(`${file}: ${JSON.stringify(text)} is missing (${place})`)
  for (const [text, translation] of Object.entries(words)) {
    if (holes(text) !== holes(translation)) problems.push(`${file}: ${JSON.stringify(text)} has other places in its translation`)
    if (!isServer && !texts.has(text)) problems.push(`${file}: ${JSON.stringify(text)} is not used any more`)
  }
}

if (problems.length > 0) {
  console.error(problems.join('\n'))
  process.exit(1)
}
console.log(`${own.size} texts and ${refusals.size} refusals of the server and ${samples.size} sample texts have all translations.`)
