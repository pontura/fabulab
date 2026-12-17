import { useEffect, useId, useRef, useState } from 'react'
import type { MiniGameSetting } from './minigameEditor'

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

      {kind === 'number' && <NumberField id={id} value={value} answer={answer} onChange={onChange} />}

      {kind === 'choice' && (
        <select id={id} className="field minigame-setting-field" value={value} onChange={(e) => onChange(e.target.value)}>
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

// Told to Unity once the edition ends (leaving the field, or Enter), as each change restarts the preview
function NumberField({ id, value, answer, onChange }: { id: string; value: string; answer: unknown; onChange: (value: string) => void }) {
  const input = useRef<HTMLInputElement>(null)
  const [text, setText] = useState(value)

  // The value as Unity kept it, but never over what is being typed
  useEffect(() => {
    if (document.activeElement !== input.current) setText(value)
  }, [value, answer])

  return (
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
      onBlur={() => text !== value && onChange(text)}
      onKeyDown={(e) => e.key === 'Enter' && e.currentTarget.blur()}
    />
  )
}
