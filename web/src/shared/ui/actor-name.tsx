import type { Actor } from '../api/types'
import { t } from '../i18n/t'

const actorTypes: Record<string, string> = { Human: t('person'), AiAgent: t('AI agent'), Integration: t('integration'), System: t('system') }

export function ActorName({ actor }: { actor: Actor }) {
  return (
    <>
      {actor.name === 'Customer' ? t('Customer') : actor.name} <span className="muted">({actorTypes[actor.type] ?? actor.type})</span>
      {actor.onBehalfOf && <>{' '}{t('for {onBehalfOf}', { onBehalfOf: actor.onBehalfOf })}</>}
    </>
  )
}
