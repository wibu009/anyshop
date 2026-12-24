import { useState } from 'react'
import { useLoad } from '../../shared/hooks/use-load'
import { ErrorBox } from '../../shared/ui/error-box'

interface Tool {
  name: string
  title: string
  description: string
  isReadOnly: boolean
  inputs: string[]
}

const json = (value: object) => JSON.stringify(value, null, 2)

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
    steps: ['Run this command on your computer, in the folder where you want to use it.', 'Start Claude Code there. The command /mcp shows whether it is connected.'],
    text: (address, key) => `claude mcp add --transport http anyshop ${address} --header "Authorization: Bearer ${key}"`,
  },
  {
    name: 'Cursor',
    steps: ['Put this into the file .cursor/mcp.json in your home folder. If the file has other servers, add only the part "anyshop".', 'Open the MCP settings of Cursor and check that "anyshop" is on.'],
    text: (address, key) => json({ mcpServers: { anyshop: { url: address, headers: { Authorization: `Bearer ${key}` } } } }),
  },
  {
    name: 'VS Code',
    steps: ['Put this into the file .vscode/mcp.json of a folder and open that folder.', 'Start the server there. VS Code asks for the key once and keeps it safe, so it is not in the file.'],
    text: (address) =>
      json({
        inputs: [{ type: 'promptString', id: 'anyshop-key', description: 'Key of AnyShop', password: true }],
        servers: { anyshop: { type: 'http', url: address, headers: { Authorization: 'Bearer ${input:anyshop-key}' } } },
      }),
  },
  {
    name: 'Codex',
    steps: ['Put this into the file .codex/config.toml in your home folder.', 'Set the variable ANYSHOP_KEY to the key before you start Codex.'],
    text: (address) => `[mcp_servers.anyshop]\nurl = "${address}"\nbearer_token_env_var = "ANYSHOP_KEY"`,
  },
  {
    name: 'Another AI',
    steps: ['Look for "MCP server", "connector" or "tools" in its settings, and add a remote server of the kind "Streamable HTTP" with these values.', 'It has to let you enter a header. Chat websites that only offer a sign-in page cannot connect yet.'],
    text: (address, key) => `Address: ${address}\nHeader:  Authorization: Bearer ${key}`,
  },
]

const wishes = [
  'What does my shop sell, and what is not set up yet?',
  'Prepare a product type for comics, with artist and number of pages.',
  'Make the start page warmer, with bigger text for older people. Show me a link when you have looked at it.',
  'Prepare an event for Mid-Autumn: lanterns, warm colors, and all cakes 10% cheaper for the last three days.',
  'Add this picture to the start page: https://…',
]

export function CopyText({ text }: { text: string }) {
  const [state, setState] = useState<'copied' | 'failed'>()
  return (
    <div className="copy-text">
      <pre>
        <code>{text}</code>
      </pre>
      <button type="button" className="secondary" onClick={() => void navigator.clipboard.writeText(text).then(() => setState('copied'), () => setState('failed'))}>
        Copy
      </button>
      <span role="status" className="muted">
        {state === 'copied' ? 'Copied.' : state === 'failed' ? 'The browser did not allow it. Select the text instead.' : ''}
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
      <h2 id="connect">How to connect</h2>
      <div className="options" role="group" aria-label="Your AI">
        {clients.map((c) => (
          <button key={c.name} type="button" className="secondary" aria-pressed={c.name === name} onClick={() => setName(c.name)}>
            {c.name}
          </button>
        ))}
      </div>
      <ol>
        <li>
          {!hasKey ? 'Create a key above and copy it. You need it in a moment.' : newKey ? 'Your new key is already in the text below, where it belongs.' : <>Create a key above. It takes the place of <code>&lt;key&gt;</code>.</>}
        </li>
        {client.steps.map((step) => (
          <li key={step}>{step}</li>
        ))}
        <li>Ask for something, such as “{wishes[0]}”.</li>
      </ol>
      <CopyText key={name + String(newKey)} text={client.text(address, newKey ?? '<key>')} />
      {isHere && <p className="muted">This address works only on this computer. A real shop has its own, and then an AI anywhere can connect.</p>}

      <h2>What you can ask for</h2>
      <ul>
        {wishes.map((wish) => (
          <li key={wish}>“{wish}”</li>
        ))}
      </ul>
      <p className="muted">Open the draft in the designer while the AI works: you see every change there at once.</p>

      <h2>What it can do</h2>
      <ErrorBox error={error} />
      <div className="tool-list">
        {tools?.map((tool) => (
          <details key={tool.name}>
            <summary>
              {tool.title} <code>{tool.name}</code> <span className="muted">{tool.isReadOnly ? 'only looks' : 'changes a draft or the pictures'}</span>
            </summary>
            <p>{tool.description}</p>
            {tool.inputs.length > 0 && (
              <p className="muted">
                It needs: <code>{tool.inputs.join(', ')}</code>
              </p>
            )}
          </details>
        ))}
      </div>
      <h3>What it can never do</h3>
      <ul>
        <li>Approve, publish or roll back. That is always up to a person.</li>
        <li>See customers, orders, payments, costs or stock.</li>
        <li>Change staff, roles, keys, payment gateways or your security settings.</li>
      </ul>
    </section>
  )
}

/** The three ways side by side, so nobody sets up the wrong one. */
export function AiWays({ here }: { here: 'ai-employees' | 'ai-assistants' | 'ai-workers' }) {
  const ways = [
    { page: 'ai-employees', name: 'AI employees', text: 'You enter the key of an AI provider, and “Ask AI” in the designer works. The easiest way, with as many AIs as you like. The provider sends a bill.' },
    { page: 'ai-assistants', name: 'AI assistant', text: 'You talk to an AI that you already use, such as Claude Code or Cursor, and it prepares drafts here through MCP. Your subscription there pays for it.' },
    { page: 'ai-workers', name: 'AI worker', text: 'A script on a computer that is always on. It does one job by itself, and can look at pictures of the web shop.' },
  ]
  return (
    <details>
      <summary>Three ways to use an AI. Which one fits?</summary>
      <dl className="ways">
        {ways.map((way) => (
          <div key={way.page}>
            <dt>{way.page === here ? `${way.name} (this page)` : <a href={`#/${way.page}`}>{way.name}</a>}</dt>
            <dd>{way.text}</dd>
          </div>
        ))}
      </dl>
    </details>
  )
}
