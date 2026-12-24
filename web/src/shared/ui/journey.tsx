import { describeStep, type JourneyStep } from '../lib/journey'
import { formatTime } from '../lib/format'
import { t } from '../i18n/t'

/** What happened to an order so far. The newest step comes first, because people look for it. */
export function Journey({ steps }: { steps: JourneyStep[] }) {
  return (
    <ol className="journey" aria-label={t('The way of the order')}>
      {steps.toReversed().map((step) => (
        <li key={`${step.kind} ${step.at}`} data-kind={step.kind}>
          <strong>{describeStep(step)}</strong>
          {step.note && <span>{step.note}</span>}
          <time dateTime={step.at}>{formatTime(step.at)}</time>
        </li>
      ))}
    </ol>
  )
}
