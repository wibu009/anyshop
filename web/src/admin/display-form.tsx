import { accents, changeDisplay, useDisplay, type Display } from './display'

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

/** Only changes how this device shows the admin area, so it needs no draft. */
export function DisplayForm() {
  return (
    <div className="card">
      <Options name="scheme" label="Brightness" options={[['auto', 'Like the device'], ['light', 'Light'], ['dark', 'Dark']]} />
      <Options name="density" label="Space" options={[['roomy', 'Roomy, for touch'], ['dense', 'Dense, for a mouse']]} />
      <Options name="size" label="Size of the text" options={[['14', 'Small'], ['16', 'Normal'], ['18', 'Large'], ['20', 'Very large']]} />
      <Options name="accent" label="Color" options={accents.map((name) => [name, name === 'calm' ? 'Calm' : name === 'rooms' ? 'One for each section' : name[0]!.toUpperCase() + name.slice(1)])} />
    </div>
  )
}
