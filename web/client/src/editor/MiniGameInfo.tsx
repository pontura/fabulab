import { useCallback, useId } from 'react'
import { RemoteImage } from '../common/RemoteImage'
import { imageUrl } from '../data/images'

// What the list of games shows of the minigame
export interface MiniGameInfoValues {
  name: string
  isPublic: boolean
}

// The thumbnail being asked to Unity
export type ThumbState = 'idle' | 'taking' | 'failed'

interface Props {
  info: MiniGameInfoValues
  onChange: (info: MiniGameInfoValues) => void
  // The saved thumbnail: of this minigame of this artist
  miniGameId: string
  ownerId: string
  // The one just taken, not saved yet (data URL)
  newThumb: string | null
  thumbState: ThumbState
  // There is a splash story to take it from
  hasSplash: boolean
  onTakeThumb: (from: 'preview' | 'splash') => void
}

// The tab "Info" of the minigame editor: its name, its thumbnail and who can see it
export function MiniGameInfo({
  info,
  onChange,
  miniGameId,
  ownerId,
  newThumb,
  thumbState,
  hasSplash,
  onTakeThumb,
}: Props) {
  const nameId = useId()
  const loadSaved = useCallback(() => imageUrl(ownerId, 'minigames', miniGameId), [ownerId, miniGameId])
  const taking = thumbState === 'taking'

  return (
    <div className="minigame-info">
      <div>
        <label className="work-dialog-label" htmlFor={nameId}>
          Nombre
        </label>
        <input
          id={nameId}
          className="field"
          value={info.name}
          maxLength={60}
          placeholder="Mi juego"
          onChange={(e) => onChange({ ...info, name: e.target.value })}
        />

        <span className="work-dialog-label">Visibilidad</span>
        <div className="work-dialog-privacy" role="radiogroup" aria-label="Visibilidad">
          {[false, true].map((isPublic) => (
            <button
              key={String(isPublic)}
              type="button"
              role="radio"
              aria-checked={info.isPublic === isPublic}
              className={`chip ${info.isPublic === isPublic ? 'is-on' : ''}`}
              onClick={() => onChange({ ...info, isPublic })}
            >
              {isPublic ? 'Público' : 'Privado'}
            </button>
          ))}
        </div>
      </div>

      <div>
        <span className="work-dialog-label">Imagen</span>
        <div className="minigame-info-thumb">
          {newThumb ? <img src={newThumb} alt="Imagen nueva del juego" /> : <RemoteImage load={loadSaved} alt="" />}
        </div>
        <button type="button" className="button button-nav" onClick={() => onTakeThumb('preview')} disabled={taking}>
          Sacar foto del juego
        </button>
        {hasSplash && (
          <button type="button" className="button button-nav" onClick={() => onTakeThumb('splash')} disabled={taking}>
            Usar la portada
          </button>
        )}
        <p className="minigame-editor-notice" aria-live="polite">
          {thumbState === 'failed' ? 'No pudimos hacer la imagen. Probá de nuevo.' : ''}
        </p>
      </div>
    </div>
  )
}
