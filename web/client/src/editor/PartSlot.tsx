import { useCallback, useEffect, useState } from 'react'
import { RemoteImage } from '../common/RemoteImage'
import { imageUrl } from '../data/images'
import { findStory } from '../data/stories'
import { findWork } from '../data/works'
import { folderOf, type PartWork, type WorkAction } from './minigameEditor'

interface Props {
  title: string
  // null: empty
  work: PartWork | null
  // It is not a part: it adds a new one
  isAdd?: boolean
  // Changes when the work may have changed: it is read again
  worksVersion: number
  // Not given: it can't be changed for another one, only removed
  onPick?: () => void
  // Not given: it can't be left empty
  onClear?: () => void
  // Opens its work in its editor, or a copy of it. Not given: it can't
  onOpen?: (action: WorkAction) => void
}

// A character, object, background or story of the minigame: its picture opens the picker
export function PartSlot({ title, work, isAdd, worksVersion, onPick, onClear, onOpen }: Props) {
  const meta = useWork(work, worksVersion)
  const folder = folderOf(work?.kind ?? 'object')
  // Its picture needs its artist: asked once the work is found
  const loadThumb = useCallback(
    () => (meta ? imageUrl(meta.userID, folder, meta.id) : Promise.resolve(null)),
    [meta, folder],
  )
  const name = !work ? (isAdd ? '' : 'Vacío') : meta === undefined ? '' : meta?.name.trim() || 'Sin nombre'

  const picture = (
    <span className="part-thumb">
      {meta && <RemoteImage key={`${meta.id}-${worksVersion}`} load={loadThumb} alt="" />}
      {!work && (
        <svg viewBox="0 0 24 24" width="32" height="32" aria-hidden="true">
          <path d="M12 5v14M5 12h14" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" />
        </svg>
      )}
    </span>
  )

  return (
    <div className="part-slot">
      {onPick ? (
        <button
          type="button"
          className="part-pick"
          onClick={onPick}
          aria-label={isAdd ? title : work ? `Cambiar ${title}: ${name}` : `Elegir ${title}`}
        >
          {picture}
        </button>
      ) : (
        picture
      )}
      {onClear && (
        <button type="button" className="part-clear" onClick={onClear} aria-label={`Quitar ${title}`} title="Quitar">
          <svg viewBox="0 0 24 24" width="16" height="16" aria-hidden="true">
            <path d="M6 6l12 12M18 6L6 18" stroke="currentColor" strokeWidth="3" strokeLinecap="round" />
          </svg>
        </button>
      )}
      <span className="part-title">{title}</span>
      <span className="part-name">{name}</span>
      {/* A deleted work can't be opened */}
      {onOpen && meta && (
        <span className="part-actions">
          <button type="button" onClick={() => onOpen('edit')} aria-label={`Editar ${name}`} title="Editar">
            <svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true">
              <path
                d="M4 20l1-4.5L16.5 4 20 7.5 8.5 19 4 20z"
                fill="none"
                stroke="currentColor"
                strokeWidth="2.2"
                strokeLinejoin="round"
              />
            </svg>
          </button>
          <button type="button" onClick={() => onOpen('duplicate')} aria-label={`Duplicar ${name}`} title="Duplicar">
            <svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true">
              <path
                d="M9 9h11v11H9zM15 9V4H4v11h5"
                fill="none"
                stroke="currentColor"
                strokeWidth="2.2"
                strokeLinejoin="round"
              />
            </svg>
          </button>
          {/* The minigame keeps a copy of each character and object: this takes it as it is now. The stories keep
              their own copies */}
          {work?.kind !== 'story' && (
            <button
              type="button"
              onClick={() => onOpen('refresh')}
              aria-label={`Actualizar ${name} con sus últimos cambios`}
              title="Actualizar"
            >
              <svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true">
                <path
                  d="M19 12a7 7 0 1 1-2.05-4.95M19 4v4.5h-4.5"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2.2"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                />
              </svg>
            </button>
          )}
        </span>
      )}
    </div>
  )
}

interface FoundWork {
  id: string
  name: string
  userID: string
}

// The work of a part. undefined: not known yet. null: it was deleted (the minigame keeps its copy)
function useWork(work: PartWork | null, version: number): FoundWork | null | undefined {
  const [found, setFound] = useState<{ key: string; meta: FoundWork | null } | null>(null)
  const kind = folderOf(work?.kind ?? 'object')
  const id = work?.id ?? ''
  const key = `${kind}/${id}`
  useEffect(() => {
    if (!id) return
    let current = true
    const find: Promise<FoundWork | null> = kind === 'stories' ? findStory(id) : findWork(kind, id)
    find
      .then((meta) => current && setFound({ key, meta }))
      .catch((e) => {
        console.error('Could not load the work of a part', e)
        if (current) setFound({ key, meta: null })
      })
    return () => {
      current = false
    }
  }, [kind, id, key, version])
  // While the work of a new id is found, the one before is not shown for it
  return found?.key === key ? found.meta : undefined
}
