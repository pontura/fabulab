import { useCallback, useEffect, useRef, useState } from 'react'
import { RemoteImage } from '../common/RemoteImage'
import { imageUrl } from '../data/images'
import { loadUserWorks, type WorkMeta } from '../data/works'

interface Props {
  // The artist signed in
  uid: string
  // A character of the artist was chosen: the editor makes the profile photo from its face, hidden
  onChoose: (characterId: string) => void
  // No character yet: make one
  onCreate: () => void
  onClose: () => void
}

// "Mi foto": the characters of the artist (public and private), to choose the one whose face is its profile photo
export function ProfilePhotoDialog({ uid, onChoose, onCreate, onClose }: Props) {
  const panel = useRef<HTMLDivElement>(null)
  const [characters, setCharacters] = useState<WorkMeta[] | null>(null)
  const [error, setError] = useState(false)

  useEffect(() => {
    panel.current?.focus()
    function onKey(e: KeyboardEvent) {
      if (e.key === 'Escape') onClose()
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [onClose])

  useEffect(() => {
    let current = true
    loadUserWorks('characters', uid)
      .then((result) => current && setCharacters(result))
      .catch((e) => {
        console.error('Could not load the characters', e)
        if (current) setError(true)
      })
    return () => {
      current = false
    }
  }, [uid])

  return (
    <div className="work-dialog-backdrop" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div
        ref={panel}
        className="work-dialog photo-dialog"
        role="dialog"
        aria-modal="true"
        aria-labelledby="photo-dialog-title"
        tabIndex={-1}
      >
        <button type="button" className="work-dialog-close" onClick={onClose} aria-label="Cerrar">
          <svg viewBox="0 0 24 24" width="22" height="22" aria-hidden="true">
            <path d="M6 6l12 12M18 6L6 18" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" />
          </svg>
        </button>

        <h2 id="photo-dialog-title" className="work-dialog-heading">
          Mi foto
        </h2>
        <p className="work-dialog-text photo-dialog-text">
          Elegí uno de tus personajes y su cara va a ser tu foto.
        </p>

        {error && <p className="section-message">No pudimos cargar tus personajes. Probá de nuevo en un rato.</p>}

        {!error && (
          <ul className="photo-grid" aria-busy={characters === null}>
            <li>
              <button type="button" className="photo-option photo-create" onClick={onCreate}>
                <span className="photo-thumb">
                  <svg viewBox="0 0 24 24" width="36" height="36" aria-hidden="true">
                    <path d="M12 5v14M5 12h14" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" />
                  </svg>
                </span>
                <span className="photo-name">Crear personaje</span>
              </button>
            </li>
            {characters === null
              ? Array.from({ length: 5 }, (_, i) => (
                  <li key={i}>
                    <span className="photo-option is-placeholder">
                      <span className="photo-thumb" />
                    </span>
                  </li>
                ))
              : characters.map((c) => <PhotoOption key={c.id} character={c} onChoose={onChoose} />)}
          </ul>
        )}
      </div>
    </div>
  )
}

function PhotoOption({ character, onChoose }: { character: WorkMeta; onChoose: (id: string) => void }) {
  const loadThumb = useCallback(
    () => imageUrl(character.userID, 'characters', character.id),
    [character.userID, character.id],
  )
  const name = character.name.trim() || 'Sin nombre'
  return (
    <li>
      <button type="button" className="photo-option" onClick={() => onChoose(character.id)}>
        <span className="photo-thumb">
          <RemoteImage load={loadThumb} alt="" />
          {!character.isPublic && <span className="work-private">Privado</span>}
        </span>
        <span className="photo-name">{name}</span>
      </button>
    </li>
  )
}
