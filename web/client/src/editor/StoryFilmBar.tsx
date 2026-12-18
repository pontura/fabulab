import { useState, type ReactNode } from 'react'
import { ConfirmDialog } from './ConfirmDialog'
import type { StoryCommand, StoryFilm, StoryOptions } from './storyEditor'

interface Props {
  film: StoryFilm
  options: StoryOptions | null
  // While playing: the seconds played (null: not told yet)
  time: number | null
  send: (command: StoryCommand) => void
}

// The keyframes of the story, one after the other as long as they last, with the buttons to play them, go through
// them, add one and delete the one shown
export function StoryFilmBar({ film, options, time, send }: Props) {
  const [isDeleting, setIsDeleting] = useState(false)
  const { keyframes, active, playing } = film
  const count = keyframes.length
  const total = keyframes.reduce((sum, seconds) => sum + seconds, 0)
  const isFirst = active <= 1
  const isLast = active >= count
  const canAdd = !playing && count < (options?.maxKeyframes ?? Infinity)

  // Where the marker is: the time played, or the start of the one shown
  const startOfActive = keyframes.slice(0, active - 1).reduce((sum, seconds) => sum + seconds, 0)
  const markerTime = playing && time !== null ? time : startOfActive
  const markerAt = total > 0 ? Math.min(markerTime / total, 1) : 0

  return (
    <div className="story-film">
      <div className="story-film-controls" role="group" aria-label="Película">
        <FilmButton
          label={playing ? 'Pausa' : 'Ver la historia'}
          isMain
          onClick={() => send({ type: 'play', play: !playing, fromStart: !playing && isLast && count > 1 })}
        >
          {playing ? <path d="M8 5v14M16 5v14" /> : <path d="M7 4l13 8-13 8z" fill="currentColor" />}
        </FilmButton>
        <FilmButton label="Primera escena" disabled={isFirst} onClick={() => send({ type: 'goto', keyframe: 1 })}>
          <path d="M6 5v14M18 5l-9 7 9 7z" />
        </FilmButton>
        <FilmButton
          label="Escena anterior"
          disabled={isFirst}
          onClick={() => send({ type: 'goto', keyframe: active - 1 })}
        >
          <path d="M15 5l-8 7 8 7" />
        </FilmButton>
        <span className="story-film-count" aria-live="polite">
          Escena {active} de {count}
        </span>
        <FilmButton
          label="Escena siguiente"
          disabled={isLast}
          onClick={() => send({ type: 'goto', keyframe: active + 1 })}
        >
          <path d="M9 5l8 7-8 7" />
        </FilmButton>
        <FilmButton label="Última escena" disabled={isLast} onClick={() => send({ type: 'goto', keyframe: count })}>
          <path d="M18 5v14M6 5l9 7-9 7z" />
        </FilmButton>
      </div>

      <div className="story-film-strip">
        <ol className="story-film-keyframes" aria-label="Escenas">
          {keyframes.map((seconds, i) => (
            <li key={i} style={{ flexGrow: seconds }}>
              <button
                type="button"
                className={`story-film-keyframe ${i + 1 === active ? 'is-on' : ''}`}
                aria-current={i + 1 === active || undefined}
                aria-label={`Escena ${i + 1}, ${formatSeconds(seconds)}`}
                onClick={() => send({ type: 'goto', keyframe: i + 1 })}
              >
                {i + 1}
              </button>
            </li>
          ))}
        </ol>
        <span className="story-film-marker" style={{ left: `${markerAt * 100}%` }} aria-hidden="true" />
      </div>

      <div className="story-film-actions">
        <button
          type="button"
          className="button button-nav"
          disabled={!canAdd}
          onClick={() => send({ type: 'addKeyframe' })}
        >
          Agregar escena
        </button>
        <button
          type="button"
          className="button button-nav"
          disabled={playing || count < 2}
          onClick={() => setIsDeleting(true)}
        >
          Borrar escena
        </button>
      </div>

      {isDeleting && (
        <ConfirmDialog
          title={`¿Borrar la escena ${active}?`}
          text="Se borra con todo lo que tiene. No se puede deshacer."
          confirmLabel="Borrar"
          onCancel={() => setIsDeleting(false)}
          onConfirm={() => {
            setIsDeleting(false)
            send({ type: 'deleteKeyframe' })
          }}
        />
      )}
    </div>
  )
}

// "2,5 s"
export function formatSeconds(seconds: number): string {
  return `${seconds.toFixed(1).replace('.', ',')} s`
}

interface FilmButtonProps {
  label: string
  onClick: () => void
  disabled?: boolean
  isMain?: boolean
  children: ReactNode
}

function FilmButton({ label, onClick, disabled, isMain, children }: FilmButtonProps) {
  return (
    <button
      type="button"
      className={`story-tool ${isMain ? 'story-film-play' : ''}`}
      onClick={onClick}
      disabled={disabled}
      aria-label={label}
      title={label}
    >
      <svg
        viewBox="0 0 24 24"
        width="24"
        height="24"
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
