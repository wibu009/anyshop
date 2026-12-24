import { useState } from 'react'
import { useLoad } from '../../shared/hooks/use-load'
import { ErrorBox } from '../../shared/ui/error-box'
import { t } from '../../shared/i18n/t'

interface Tool {
  name: string
  title: string
  description: string
  isReadOnly: boolean
  inputs: string[]
}

const json = (value: object) => JSON.stringify(value, null, 2)

const cursor = (address: string, key: string) => json({ mcpServers: { anyshop: { url: address, headers: { Authorization: `Bearer ${key}` } } } })

interface Client {
  name: string
  /** Where the text goes. */
  steps: string[]
  text: (address: string, key: string) => string
}

/** How each AI wants to hear about a server. Its own documentation wins if it changes. */
const clients: Client[] = [
  {
    name: 'Claude Code',
    steps: [t('Run this command on your computer, in the folder where you want to use it.'), t('Start Claude Code there. The command /mcp shows whether it is connected.')],
    text: (address, key) => `claude mcp add --transport http anyshop ${address} --header "Authorization: Bearer ${key}"`,
  },
  {
    name: 'Cursor',
    steps: [t('Put this into the file .cursor/mcp.json in your home folder. If the file has other servers, add only the part "anyshop".'), t('Open the MCP settings of Cursor and check that "anyshop" is on.')],
    text: cursor,
  },
  {
    name: 'VS Code',
    steps: [t('Put this into the file .vscode/mcp.json of a folder and open that folder.'), t('Start the server there. VS Code asks for the key once and keeps it safe, so it is not in the file.')],
    text: (address) =>
      json({
        inputs: [{ type: 'promptString', id: 'anyshop-key', description: t('Key of AnyShop'), password: true }],
        servers: { anyshop: { type: 'http', url: address, headers: { Authorization: 'Bearer ${input:anyshop-key}' } } },
      }),
  },
  {
    name: 'Codex',
    steps: [t('Put this into the file .codex/config.toml in your home folder.'), t('Set the variable ANYSHOP_KEY to the key before you start Codex.')],
    text: (address) => `[mcp_servers.anyshop]\nurl = "${address}"\nbearer_token_env_var = "ANYSHOP_KEY"`,
  },
  {
    name: 'LM Studio',
    steps: [t('Open the file mcp.json in LM Studio: the tab "Program", "Install", "Edit mcp.json". Put this into it. If the file has other servers, add only the part "anyshop".'), t('Load a model that can use tools, and turn on "anyshop" in the chat. The AI then runs on your own computer.')],
    text: cursor,
  },
  {
    name: t('Another AI'),
    steps: [t('Look for "MCP server", "connector" or "tools" in its settings, and add a remote server of the kind "Streamable HTTP" with these values.'), t('It has to let you enter a header. Chat websites that only offer a sign-in page cannot connect yet.')],
    text: (address, key) => `${t('Address')}: ${address}\nHeader:  Authorization: Bearer ${key}`,
  },
]

const wishes = [
  t('What does my shop sell, and what is not set up yet?'),
  t('Prepare a product type for comics, with artist and number of pages.'),
  t('Make the start page warmer, with bigger text for older people. Show me a link when you have looked at it.'),
  t('Prepare an event for Mid-Autumn: lanterns, warm colors, and all cakes 10% cheaper for the last three days.'),
  t('Add this picture to the start page: https://…'),
]

/** Without https, a browser has no clipboard at all. */
const copy = async (text: string) => navigator.clipboard.writeText(text)

export function CopyText({ text }: { text: string }) {
  const [state, setState] = useState<'copied' | 'failed'>()
  return (
    <div className="copy-text">
      <pre>
        <code>{text}</code>
      </pre>
      <button type="button" className="secondary" onClick={() => void copy(text).then(() => setState('copied'), () => setState('failed'))}>
        {t('Copy')}
      </button>
      <span role="status" className="muted">
        {state === 'copied' ? t('Copied.') : state === 'failed' ? t('The browser did not allow it. Select the text instead.') : ''}
      </span>
    </div>
  )
}

/** Everything somebody needs to connect an AI, and what it can do then. */
export function ConnectGuide({ newKey }: { newKey?: string }) {
  const [name, setName] = useState(clients[0]!.name)
  const { data: tools, error } = useLoad<Tool[]>('/configuration/assistant-tools')
  const address = `${window.location.origin}/api/mcp`
  const client = clients.find((c) => c.name === name)!
  // Some ask for the key themselves, which is safer than a file.
  const hasKey = client.text(address, '<key>').includes('<key>')
  const isHere = ['localhost', '127.0.0.1'].includes(window.location.hostname)
  return (
    <section aria-labelledby="connect">
      <h2 id="connect">{t('How to connect')}</h2>
      <div className="options" role="group" aria-label={t('Your AI')}>
        {clients.map((c) => (
          <button key={c.name} type="button" className="secondary" aria-pressed={c.name === name} onClick={() => setName(c.name)}>
            {c.name}
          </button>
        ))}
      </div>
      <ol>
        <li>
          {!hasKey ? t('Create a key above and copy it. You need it in a moment.') : newKey ? t('Your new key is already in the text below, where it belongs.') : <>{t('Create a key above. It takes the place of {code}.', { code: <code>&lt;key&gt;</code> })}</>}
        </li>
        {client.steps.map((step) => (
          <li key={step}>{step}</li>
        ))}
        <li>{t('Ask for something, such as “{part}”.', { part: wishes[0] })}</li>
      </ol>
      <CopyText key={name + String(newKey)} text={client.text(address, newKey ?? '<key>')} />
      {hasKey && <p className="muted">{t('The key is then in a file on your computer, so do this only on one that is yours. If it gets lost, disconnect the AI on the page “AI”.')}</p>}
      {isHere && <p className="muted">{t('This address works only on this computer. A real shop has its own, and then an AI anywhere can connect.')}</p>}

      <h2>{t('What you can ask for')}</h2>
      <ul>
        {wishes.map((wish) => (
          <li key={wish}>“{wish}”</li>
        ))}
      </ul>
      <p className="muted">{t('Open the draft in the designer while the AI works: you see every change there at once.')}</p>

      <h2>{t('What it can do')}</h2>
      <ErrorBox error={error} />
      <div className="tool-list">
        {tools?.map((tool) => (
          <details key={tool.name}>
            <summary>
              {tool.title} <code>{tool.name}</code> <span className="muted">{tool.isReadOnly ? t('only looks') : t('changes a draft or the pictures')}</span>
            </summary>
            <p>{tool.description}</p>
            {tool.inputs.length > 0 && (
              <p className="muted">
                {t('It needs: {code}', { code: <code>{tool.inputs.join(', ')}</code> })}
              </p>
            )}
          </details>
        ))}
      </div>
      <h3>{t('What it can never do')}</h3>
      <ul>
        <li>{t('Approve, publish or roll back. That is always up to a person.')}</li>
        <li>{t('See customers, orders, payments, costs or stock.')}</li>
        <li>{t('Change staff, roles, keys, payment gateways or your security settings.')}</li>
      </ul>
    </section>
  )
}
