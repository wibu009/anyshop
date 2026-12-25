import { local, readStored, store } from '../lib/storage'
import { setServerWords } from './say'
import { setWords } from './t'

/** To add one: put its two files next to the others, and its own name here. */
export const languages = { en: 'English', vi: 'Tiếng Việt' }
export type Language = keyof typeof languages

const key = 'anyshop.language'

function choose(): Language {
  // Without a storage, the address says it.
  const saved = readStored<string>(local, key) ?? new URLSearchParams(globalThis.location?.search).get('lang')
  const wanted = saved ? [saved] : (navigator.languages ?? [navigator.language])
  return wanted.map((l) => l.slice(0, 2)).find((l): l is Language => l in languages) ?? 'en'
}

export const language: Language = choose()

/** Better a page in English than an empty one. */
const patience = 5000

/** Everything else is loaded afterwards, so lists of names can be translated once, where they are written. */
export async function loadLanguage() {
  if (language !== 'en') {
    try {
      const files = import.meta.glob<Record<string, string>>(['./*.json', '!./*.starter.json'], { import: 'default' })
      const late = new Promise<never>((_, reject) => setTimeout(() => reject(new Error('The language did not arrive.')), patience))
      const [words, serverWords] = await Promise.race([Promise.all([files[`./${language}.json`]!(), files[`./${language}.server.json`]!()]), late])
      setWords(words)
      setServerWords(serverWords)
    } catch {
      // English is better than an empty page.
      return
    }
  }
  document.documentElement.lang = language
}

/** The page starts again, because everything on it changes. What people typed and did not save yet is asked for by the browser. */
export function changeLanguage(next: Language) {
  store(local, key, next)
  if (readStored<string>(local, key) === next) location.reload()
  else location.search = `?lang=${next}`
}
