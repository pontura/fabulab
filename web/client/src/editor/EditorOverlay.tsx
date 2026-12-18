import { useMemo, type ReactNode } from 'react'
import { asset } from '../common/asset'
import { UnityAppOverlay } from '../common/UnityAppOverlay'
import { MiniGameEditorOverlay } from './MiniGameEditorOverlay'
import { StoryEditorOverlay } from './StoryEditorOverlay'

// The Unity WebGL build of the scene Editor. By default it is served by this site from public/editor
const EDITOR_URL = import.meta.env.VITE_EDITOR_URL || asset('editor/index.html')

// What the editor opens (WebEditorController.WorkType). Without id it creates a new one.
// minigame: always with id; editing one of another user saves a copy (the originals are made in the Unity editor).
// storygame: plays a story game (games/{id}, ex: como_termina), with its id
// profilephoto: makes the profile photo from a character of the user (its id) on its own, hidden, and closes
// characterview: shows a character (its id) alone, full screen, with random animations and expressions (also guests)
export type EditorWorkType =
  | 'story'
  | 'character'
  | 'object'
  | 'background'
  | 'minigame'
  | 'storygame'
  | 'profilephoto'
  | 'characterview'

export interface EditorRequest {
  type: EditorWorkType
  id?: string
}

const texts = {
  missing: 'El editor todavía no está publicado.',
  error: 'No pudimos abrir el editor.',
  signedOut: 'Tenés que ingresar para editar.',
}

const photoTexts = {
  ...texts,
  error: 'No pudimos hacer tu foto. Probá de nuevo en un rato.',
  signedOut: 'Tenés que ingresar para hacer tu foto.',
}

const viewTexts = {
  ...texts,
  error: 'No pudimos mostrar este personaje.',
  signedOut: 'No pudimos mostrar este personaje.',
}

interface Props {
  request: EditorRequest | null
  // The editor was left. It may have saved changes
  onClose: () => void
  // characterview: shown under the character (its author, likes...)
  info?: ReactNode
}

// Every edition starts a new editor: Unity loads again with the work in its URL
export function EditorOverlay({ request, onClose, info }: Props) {
  const url = useMemo(() => {
    if (!request) return null
    const params = new URLSearchParams({ type: request.type })
    if (request.id) params.set('id', request.id)
    return `${EDITOR_URL}?${params}`
  }, [request])
  const isPhoto = request?.type === 'profilephoto'
  const isView = request?.type === 'characterview'

  // The parts, the settings and saving are in the page, Unity shows the preview
  if (request?.type === 'minigame' && url) return <MiniGameEditorOverlay url={url} texts={texts} onClose={onClose} />
  // The works to add, the name and saving are in the page, Unity shows the story and its timeline
  if (request?.type === 'story' && url) return <StoryEditorOverlay url={url} texts={texts} onClose={onClose} />

  return (
    <UnityAppOverlay
      url={url}
      source="fabulab-editor"
      label={isPhoto ? 'Mi foto' : isView ? 'Personaje' : 'Editor'}
      texts={isPhoto ? photoTexts : isView ? viewTexts : texts}
      onClose={onClose}
      hidden={isPhoto}
      // Only looking: guests too, and closed from the page (the view has no UI), with its info under it
      allowGuests={isView}
      layout={isView ? 'card' : 'full'}
      info={isView ? info : undefined}
    />
  )
}
