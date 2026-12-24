import { accents, changeDisplay, useDisplay, type Display } from './display'
import { t } from '../shared/i18n/t'

function Options<K extends keyof Display>(props: { name: K; label: string; options: [value: Display[K], label: string][] }) {
  const display = useDisplay()
  return (
    <fieldset className="options">
      <legend>{props.label}</legend>
      {props.options.map(([value, label]) => (
        <label key={value}>
          <input type="radio" name={props.name} checked={display[props.name] === value} onChange={() => changeDisplay({ [props.name]: value })} />
          <span>{label}</span>
        </label>
      ))}
    </fieldset>
  )
}

const accentNames: Record<string, string> = { cobalt: t('Cobalt'), pine: t('Pine'), brick: t('Brick'), plum: t('Plum') }

/** Only changes how this device shows the admin area, so it needs no draft. */
export function DisplayForm() {
  return (
    <div className="card">
      <Options name="scheme" label={t('Brightness')} options={[['auto', t('Like the device')], ['light', t('Light')], ['dark', t('Dark')]]} />
      <Options name="density" label={t('Space')} options={[['roomy', t('Roomy, for touch')], ['dense', t('Dense, for a mouse')]]} />
      <Options name="size" label={t('Size of the text')} options={[['14', t('Small')], ['16', t('Normal')], ['18', t('Large')], ['20', t('Very large')]]} />
      <Options name="accent" label={t('Color')} options={accents.map((name) => [name, name === 'calm' ? t('None') : accentNames[name] ?? name])} />
    </div>
  )
}
