import { useEffect, useId, useState } from 'react'
import { formatSeconds } from './StoryFilmBar'
import type { StoryCommand, StoryFilm, StoryOptions } from './storyEditor'

interface Props {
  film: StoryFilm
  options: StoryOptions
  hasBackground: boolean
  // A background of the artist: it can be duplicated (the copy is used in this keyframe only)
  ownBackground: boolean
  send: (command: StoryCommand) => void
}

const lightingLabels: Record<string, string> = {
  default: 'Normal',
  calida: 'Cálida',
  fria: 'Fría',
}

// The settings of the scene shown: how long it lasts, whether its characters and objects move to where they are in
// the next one (its transition), its camera and the light of its background
export function StorySceneSettings({ film, options, hasBackground, ownBackground, send }: Props) {
  const durationId = useId()
  const lightId = useId()
  const seconds = film.keyframes[film.active - 1] ?? options.minDuration
  // Its own copy while it is dragged: the answers of Unity come late
  const [duration, setDuration] = useState(seconds)
  useEffect(() => setDuration(seconds), [seconds, film.active])

  const lighting = options.lightings.find((l) => l.id === film.lightingId) ?? options.lightings[0]
  const steps = lighting?.steps.length ?? 1

  return (
    <div className="story-scene">
      <h3 className="minigame-editor-subtitle">Escena {film.active}</h3>

      <label className="work-dialog-label" htmlFor={durationId}>
        Duración: {formatSeconds(duration)}
      </label>
      <input
        id={durationId}
        type="range"
        className="story-range"
        min={options.minDuration}
        max={options.maxDuration}
        step={0.1}
        value={duration}
        disabled={film.playing}
        onChange={(e) => {
          const value = Number(e.target.value)
          setDuration(value)
          send({ type: 'duration', seconds: value })
        }}
      />

      <span className="work-dialog-label">Al pasar a la escena siguiente</span>
      {/* Off: they jump to where they are in the next one */}
      <label className="story-check">
        <input
          type="checkbox"
          checked={film.transition}
          onChange={(e) => send({ type: 'transition', on: e.target.checked })}
        />
        Se mueven los personajes y objetos
      </label>

      <span className="work-dialog-label">Cámara</span>
      {film.cameraEditing ? (
        <div className="story-camera">
          <div className="work-dialog-privacy" role="radiogroup" aria-label="Plano">
            {options.cameras.map((name, index) => (
              <button
                key={name}
                type="button"
                role="radio"
                aria-checked={film.camera === index}
                className={`chip ${film.camera === index ? 'is-on' : ''}`}
                onClick={() => send({ type: 'cameraZoom', index })}
              >
                {name}
              </button>
            ))}
          </div>
          {film.camera > 0 && (
            <p className="minigame-editor-notice">Arrastrá el recuadro en la escena para elegir qué se ve.</p>
          )}
          <label className="story-check">
            <input
              type="checkbox"
              checked={film.cameraTween}
              onChange={(e) => send({ type: 'cameraTween', on: e.target.checked })}
            />
            Moverse suave hasta la cámara de la escena siguiente
          </label>
          <button type="button" className="button button-primary" onClick={() => send({ type: 'camera', open: false })}>
            Listo
          </button>
        </div>
      ) : (
        <div className="story-camera-closed">
          <span>{options.cameras[film.camera] ?? ''}</span>
          <button
            type="button"
            className="button button-nav"
            disabled={film.playing}
            onClick={() => send({ type: 'camera', open: true })}
          >
            Cambiar cámara
          </button>
        </div>
      )}

      {hasBackground && lighting && (
        <>
          <span className="work-dialog-label">Luz del fondo</span>
          <div className="work-dialog-privacy" role="radiogroup" aria-label="Luz del fondo">
            {options.lightings.map((l) => (
              <button
                key={l.id}
                type="button"
                role="radio"
                aria-checked={lighting.id === l.id}
                className={`chip ${lighting.id === l.id ? 'is-on' : ''}`}
                onClick={() => send({ type: 'lighting', id: l.id })}
              >
                {lightingLabels[l.id] ?? l.id}
              </button>
            ))}
          </div>
          <label className="work-dialog-label" htmlFor={lightId}>
            Más oscuro · Más claro
          </label>
          <input
            id={lightId}
            type="range"
            className="story-range story-light"
            min={0}
            max={steps - 1}
            step={1}
            value={Math.min(film.lightingValue, steps - 1)}
            // The colors the background takes, from darker to lighter
            style={{ background: `linear-gradient(to right, ${lighting.steps.map(opaque).join(', ')})` }}
            onChange={(e) => send({ type: 'lightingValue', value: Number(e.target.value) })}
          />

          <button
            type="button"
            className="button button-nav story-edit-background"
            onClick={() => send({ type: 'editBackground' })}
          >
            Editar fondo
          </button>
          {ownBackground && (
            <button
              type="button"
              className="button button-nav story-edit-background"
              onClick={() => send({ type: 'duplicateBackground' })}
            >
              Duplicar fondo
            </button>
          )}
        </>
      )}
    </div>
  )
}

// A step of the light over white, as it looks on a light background ("#rrggbbaa" to "rgb()")
function opaque(color: string): string {
  const n = parseInt(color.slice(1), 16)
  const a = (n & 0xff) / 255
  const mix = (c: number) => Math.round(c * a + 255 * (1 - a))
  return `rgb(${mix((n >>> 24) & 0xff)}, ${mix((n >>> 16) & 0xff)}, ${mix((n >>> 8) & 0xff)})`
}
