import { useEffect, useRef, useState, type ReactNode } from 'react'
import { asset } from '../common/asset'
import { findWork } from '../data/works'
import type { StoryCommand, StoryFont, StoryOptions, StorySelected } from './storyEditor'

interface Props {
  selected: StorySelected
  options: StoryOptions | null
  send: (command: StoryCommand) => void
}

const titles: Record<StorySelected['kind'], string> = {
  character: 'Personaje',
  object: 'Objeto',
  balloon: 'Diálogo',
}

// Milliseconds the text waits after the last key before it goes to the story
const TEXT_DELAY = 150

// The tools of the one selected in the story: its actions and expressions (a character), its text, letter and colors
// (a balloon), and turning it, its size, replacing, editing and removing it
export function StorySelectionTools({ selected, options, send }: Props) {
  const [moreOpen, setMoreOpen] = useState<'anims' | 'expressions' | null>(
    selected.kind === 'character' ? 'anims' : null,
  )
  const isCharacter = selected.kind === 'character'
  const isBalloon = selected.kind === 'balloon'
  const workName = useWorkName(selected)

  return (
    <div className="story-selection">
      <div className="story-selection-head">
        <h3 className="minigame-editor-subtitle">
          {titles[selected.kind]}
          {workName && `: ${workName}`}
        </h3>
        <button type="button" className="button button-primary" onClick={() => send({ type: 'deselect' })}>
          Listo
        </button>
      </div>

      {isBalloon && <BalloonText selected={selected} send={send} />}

      <div className="story-tool-row" role="group" aria-label="Acomodar">
        <ToolButton label="Más chico" onClick={() => send({ type: 'scale', up: false })}>
          <path d="M6 12h12" />
        </ToolButton>
        <ToolButton label="Más grande" onClick={() => send({ type: 'scale', up: true })}>
          <path d="M12 6v12M6 12h12" />
        </ToolButton>
        <ToolButton label="Girar a la izquierda" onClick={() => send({ type: 'rotate', left: true })}>
          <path d="M8 7H5V4M5.5 7.5A8 8 0 1 1 4 13" />
        </ToolButton>
        <ToolButton label="Girar a la derecha" onClick={() => send({ type: 'rotate', left: false })}>
          <path d="M16 7h3V4M18.5 7.5A8 8 0 1 0 20 13" />
        </ToolButton>
        <ToolButton label="Dar vuelta" onClick={() => send({ type: 'flip' })} isOn={selected.flipped}>
          <path d="M12 3v18M9 7L4 17h5zM15 7l5 10h-5z" />
        </ToolButton>
      </div>

      {isCharacter && options && (
        <>
          <div className="minigame-tabs" role="group" aria-label="Qué querés cambiar del personaje">
            <button
              type="button"
              className={`chip ${moreOpen === 'anims' ? 'is-on' : ''}`}
              aria-pressed={moreOpen === 'anims'}
              onClick={() => setMoreOpen('anims')}
            >
              Acciones
            </button>
            <button
              type="button"
              className={`chip ${moreOpen === 'expressions' ? 'is-on' : ''}`}
              aria-pressed={moreOpen === 'expressions'}
              onClick={() => setMoreOpen('expressions')}
            >
              Expresiones
            </button>
          </div>
          {moreOpen === 'anims' && (
            <ChoiceList
              label="Acciones"
              items={options.anims}
              current={selected.anim}
              onChoose={(id) => send({ type: 'anim', id })}
            />
          )}
          {moreOpen === 'expressions' && (
            <ChoiceList
              label="Expresiones"
              items={options.expressions}
              current={selected.expression}
              onChoose={(id) => send({ type: 'expression', id })}
            />
          )}
        </>
      )}

      {isBalloon && options && (
        <>
          <span className="work-dialog-label">Letra</span>
          <FontList
            fonts={options.fonts}
            current={selected.fontId}
            onChoose={(id) => send({ type: 'font', id: String(id) })}
          />

          <ColorList
            label="Color del globo"
            colors={options.colors}
            current={selected.bgColor ?? ''}
            onChoose={(bg) => send({ type: 'colors', bg, font: selected.fontColor ?? '' })}
          />
          <ColorList
            label="Color de la letra"
            colors={options.colors}
            current={selected.fontColor ?? ''}
            onChoose={(font) => send({ type: 'colors', bg: selected.bgColor ?? '', font })}
          />
        </>
      )}

      <div className="story-tool-row" role="group" aria-label="Copiar y ordenar">
        <ToolButton label="Duplicar" onClick={() => send({ type: 'duplicate' })}>
          <path d="M9 9h10v10H9zM5 15V5h10" />
        </ToolButton>
        {!isBalloon && (
          <>
            <ToolButton label="Mandar al frente" onClick={() => send({ type: 'front' })}>
              <path d="M4 14h11v6H4zM9 10h11v6M12 3v6M9 6l3-3 3 3" />
            </ToolButton>
            <ToolButton label="Mandar atrás de todo" onClick={() => send({ type: 'back' })}>
              <path d="M9 4h11v6H9zM4 8h11v6H4M12 15v6M9 18l3 3 3-3" />
            </ToolButton>
          </>
        )}
      </div>

      <div className="story-selection-actions">
        {!isBalloon && (
          <>
            <button type="button" className="button button-nav" onClick={() => send({ type: 'replace' })}>
              Reemplazar
            </button>
            <button type="button" className="button button-nav" onClick={() => send({ type: 'edit' })}>
              {isCharacter ? 'Editar personaje' : 'Editar objeto'}
            </button>
          </>
        )}
        <button type="button" className="button button-danger" onClick={() => send({ type: 'remove' })}>
          Borrar
        </button>
      </div>
    </div>
  )
}

// The text of the balloon: written here, it goes to the story as it is typed
// The name of the selected character or object (null: a balloon, still loading, or a work without a name, ex:
// deleted by its author: the story shows its own copy)
function useWorkName(selected: StorySelected): string | null {
  const [name, setName] = useState<string | null>(null)
  const { kind, workId } = selected
  useEffect(() => {
    setName(null)
    if (kind === 'balloon' || !workId) return
    let current = true
    findWork(kind === 'character' ? 'characters' : 'so', workId)
      .then((work) => {
        if (current) setName(work?.name.trim() || null)
      })
      .catch(() => {})
    return () => {
      current = false
    }
  }, [kind, workId])
  return name
}

function BalloonText({ selected, send }: { selected: StorySelected; send: (command: StoryCommand) => void }) {
  const field = useRef<HTMLTextAreaElement>(null)
  // Its own copy: the answers of Unity come late and would move the cursor while typing
  const [text, setText] = useState(selected.text ?? '')
  const timer = useRef<number | null>(null)

  // Another balloon: its text
  useEffect(() => {
    setText(selected.text ?? '')
  }, [selected.itemName]) // not on its text: it comes back late while typing

  useEffect(() => {
    if (selected.focusText) {
      field.current?.focus()
      field.current?.select()
    }
  }, [selected.focusText, selected.itemName])

  // What was typed last is sent before it goes away (another balloon, or "Listo")
  const pending = useRef<string | null>(null)
  useEffect(
    () => () => {
      if (timer.current !== null) window.clearTimeout(timer.current)
      if (pending.current !== null) send({ type: 'text', text: pending.current })
    },
    [send, selected.itemName],
  )

  const change = (value: string) => {
    setText(value)
    pending.current = value
    if (timer.current !== null) window.clearTimeout(timer.current)
    timer.current = window.setTimeout(() => {
      timer.current = null
      pending.current = null
      send({ type: 'text', text: value })
    }, TEXT_DELAY)
  }

  return (
    <>
      <label className="work-dialog-label" htmlFor={`balloon-${selected.itemName}`}>
        Texto
      </label>
      <textarea
        ref={field}
        id={`balloon-${selected.itemName}`}
        className="field story-balloon-text"
        value={text}
        rows={3}
        maxLength={200}
        placeholder="Escribí lo que dice"
        onChange={(e) => change(e.target.value)}
      />
    </>
  )
}

interface ToolProps {
  label: string
  onClick: () => void
  isOn?: boolean
  children: ReactNode
}

function ToolButton({ label, onClick, isOn, children }: ToolProps) {
  return (
    <button
      type="button"
      className={`story-tool ${isOn ? 'is-on' : ''}`}
      onClick={onClick}
      aria-label={label}
      title={label}
      aria-pressed={isOn}
    >
      <svg
        viewBox="0 0 24 24"
        width="26"
        height="26"
        fill="none"
        stroke="currentColor"
        strokeWidth="2.4"
        strokeLinecap="round"
        strokeLinejoin="round"
        aria-hidden="true"
      >
        {children}
      </svg>
    </button>
  )
}

interface ChoiceProps {
  label: string
  items: { id: string; label: string }[]
  current: string | null
  onChoose: (id: string) => void
}

function ChoiceList({ label, items, current, onChoose }: ChoiceProps) {
  return (
    <div className="story-choices" role="group" aria-label={label}>
      {items.map((item) => (
        <button
          key={item.id}
          type="button"
          className={`chip ${current === item.id ? 'is-on' : ''}`}
          aria-pressed={current === item.id}
          onClick={() => onChoose(item.id)}
        >
          {item.label}
        </button>
      ))}
    </div>
  )
}

// Each letter loaded once in the page, by its file
const loadedFonts = new Map<string, Promise<void>>()

function fontFamilyOf(font: StoryFont): string {
  return `story-font-${font.id}`
}

function loadFont(font: StoryFont): Promise<void> {
  let loading = loadedFonts.get(font.file)
  if (!loading) {
    const face = new FontFace(fontFamilyOf(font), `url("${asset(`fonts/story/${font.file}`)}")`)
    loading = face
      .load()
      .then((loaded) => {
        document.fonts.add(loaded)
      })
      .catch((e) => console.warn('Could not load the letter', font.file, e))
    loadedFonts.set(font.file, loading)
  }
  return loading
}

function FontList({
  fonts,
  current,
  onChoose,
}: {
  fonts: StoryFont[]
  current: number
  onChoose: (id: number) => void
}) {
  useEffect(() => {
    fonts.forEach(loadFont)
  }, [fonts])
  return (
    <div className="story-fonts" role="radiogroup" aria-label="Letra">
      {fonts.map((font) => (
        <button
          key={font.id}
          type="button"
          role="radio"
          aria-checked={current === font.id}
          aria-label={font.label}
          title={font.label}
          className={`story-font ${current === font.id ? 'is-on' : ''}`}
          style={{ fontFamily: `${fontFamilyOf(font)}, sans-serif` }}
          onClick={() => onChoose(font.id)}
        >
          Hola
        </button>
      ))}
    </div>
  )
}

interface ColorProps {
  label: string
  colors: StoryOptions['colors']
  current: string
  onChoose: (value: string) => void
}

function ColorList({ label, colors, current, onChoose }: ColorProps) {
  return (
    <>
      <span className="work-dialog-label">{label}</span>
      <div className="story-colors" role="radiogroup" aria-label={label}>
        {colors.map((c) => (
          <button
            key={c.value || 'default'}
            type="button"
            role="radio"
            aria-checked={current === c.value}
            aria-label={c.label}
            title={c.label}
            className={`story-color ${current === c.value ? 'is-on' : ''} ${c.color ? '' : 'is-plain'}`}
            style={c.color ? { background: c.color } : undefined}
            onClick={() => onChoose(c.value)}
          >
            {!c.color && (c.value ? '–' : 'Auto')}
          </button>
        ))}
      </div>
    </>
  )
}
