import type { ReactNode } from 'react'

const bold = (line: string): ReactNode[] =>
  line.split(/\*\*(.+?)\*\*/).map((part, i) => (i % 2 === 1 ? <strong key={i}>{part}</strong> : part))

/** Empty lines make paragraphs, lines that start with "- " make a list, and **stars** make bold text. Nothing is HTML. */
export function RichText({ text }: { text: string }) {
  return text
    .split(/\n\s*\n/)
    .filter((part) => part.trim())
    .map((part, index) => {
      const lines = part.split('\n').filter((line) => line.trim())
      if (lines.every((line) => line.trimStart().startsWith('- '))) {
        return (
          <ul key={index}>
            {lines.map((line, i) => (
              <li key={i}>{bold(line.trimStart().slice(2))}</li>
            ))}
          </ul>
        )
      }
      return (
        <p key={index}>
          {lines.map((line, i) => (
            <span key={i}>
              {i > 0 && <br />}
              {bold(line)}
            </span>
          ))}
        </p>
      )
    })
}
