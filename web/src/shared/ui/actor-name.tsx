import type { Actor } from '../api/types'

const actorTypes: Record<string, string> = { Human: 'person', AiAgent: 'AI agent', Integration: 'integration', System: 'system' }

export function ActorName({ actor }: { actor: Actor }) {
  return (
    <>
      {actor.name} <span className="muted">({actorTypes[actor.type] ?? actor.type})</span>
      {actor.onBehalfOf && <> for {actor.onBehalfOf}</>}
    </>
  )
}
