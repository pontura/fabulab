import { useEffect, useId, useRef, useState } from 'react'
import type { MiniGameSetting, SettingRange } from './minigameEditor'

interface Props {
  settings: MiniGameSetting[]
  // The value of each setting now, by its id. A new object every time Unity answers
  values: Record<string, string>
  onChange: (id: string, value: string) => void
}

export function MiniGameSettings({ settings, values, onChange }: Props) {
  return (
    <div className="minigame-settings">
      {settings.map((setting) => (
        <SettingField
          key={setting.id}
          setting={setting}
          value={values[setting.id] ?? ''}
          answer={values}
          onChange={(value) => onChange(setting.id, value)}
        />
      ))}
    </div>
  )
}

interface FieldProps {
  setting: MiniGameSetting
  value: string
  // Changes every time Unity answers, also when the value is the same (ex: an invalid number was typed)
  answer: unknown
  onChange: (value: string) => void
}

function SettingField({ setting, value, answer, onChange }: FieldProps) {
  const id = useId()
  const { kind, title, official } = setting
  const options = setting.options ?? []
  const officialOption = options.find((o) => o.value === official)
  const officialLabel = kind === 'number' ? official : officialOption?.label

  return (
    <div className="minigame-setting">
      {/* The swatches are a group of buttons: named by the title, not labelled */}
      {kind === 'color' ? (
        <span id={id} className="minigame-setting-title">
          {title}
        </span>
      ) : (
        <label htmlFor={id} className="minigame-setting-title">
          {title}
        </label>
      )}

      {kind === 'number' && (
        <NumberField id={id} value={value} answer={answer} range={setting.range ?? null} onChange={onChange} />
      )}

      {kind === 'choice' && (
        <select
          id={id}
          className="field minigame-setting-field"
          value={value}
          onChange={(e) => onChange(e.target.value)}
        >
          {/* A value that is not in the list any more: shown as it is, not as the first option */}
          {!options.some((o) => o.value === value) && <option value={value}>{value}</option>}
          {options.map((o) => (
            <option key={o.value} value={o.value}>
              {o.label}
            </option>
          ))}
        </select>
      )}

      {kind === 'color' && (
        <div className="color-options" role="group" aria-labelledby={id}>
          {options.map((o) => (
            <button
              key={o.value}
              type="button"
              className={o.color ? 'color-option' : 'color-option is-text'}
              style={o.color ? { background: o.color } : undefined}
              aria-pressed={o.value === value}
              aria-label={o.label}
              title={o.label}
              onClick={() => o.value !== value && onChange(o.value)}
            >
              {o.color ? null : o.label}
            </button>
          ))}
        </div>
      )}

      {officialLabel && <span className="minigame-setting-official">Original: {officialLabel}</span>}
    </div>
  )
}

interface NumberFieldProps {
  id: string
  value: string
  answer: unknown
  // Between two values: a slider next to the field (null: only the field)
  range: SettingRange | null
  onChange: (value: string) => void
}

// Told to Unity once the edition ends (leaving the field, Enter, or letting go of the slider), as each change
// restarts the preview
function NumberField({ id, value, answer, range, onChange }: NumberFieldProps) {
  const input = useRef<HTMLInputElement>(null)
  const slider = useRef<HTMLInputElement>(null)
  const [text, setText] = useState(value)

  // The value as Unity kept it, but never over what is being typed or dragged
  useEffect(() => {
    const active = document.activeElement
    if (active !== input.current && active !== slider.current) setText(value)
  }, [value, answer])

  const commit = () => text !== value && onChange(text)

  const field = (
    <input
      ref={input}
      id={id}
      className="field minigame-setting-field"
      // Not type="number": it refuses the decimal comma in some browsers. Unity takes both
      type="text"
      inputMode="decimal"
      autoComplete="off"
      value={text}
      onChange={(e) => setText(e.target.value)}
      onBlur={commit}
      onKeyDown={(e) => e.key === 'Enter' && e.currentTarget.blur()}
    />
  )
  if (!range) return field

  // The slider shows what is typed while it is a number (the decimal comma too), else the value Unity kept
  const typed = Number(text.trim().replace(',', '.'))
  const shown = Number.isFinite(typed) && text.trim() !== '' ? typed : Number(value)
  return (
    <div className="minigame-setting-range">
      <input
        ref={slider}
        type="range"
        className="story-range"
        min={range.min}
        max={range.max}
        step={range.step}
        value={Math.min(range.max, Math.max(range.min, shown))}
        aria-label="Elegir con la barra"
        onChange={(e) => setText(e.target.value)}
        // Told when it is let go (mouse, finger) or moved with the keys
        onPointerUp={commit}
        onKeyUp={commit}
        onBlur={commit}
      />
      {field}
    </div>
  )
}
