import { useEffect, useState } from 'react'
import { UserAvatar, useUsername } from '../common/UserAvatar'
import { findWork, type WorkMeta } from '../data/works'
import { CharacterAppearances } from './CharacterAppearances'
import { useHomeActions } from './HomeActions'
import { LikeButton } from './LikeButton'
import { MakeMyVersionLink } from './MakeMyVersionLink'

interface Props {
  characterId: string
  // "Hacer mi versión": the view closes and the editor opens the character (saved as a new one of the artist)
  onMakeVersion: () => void
  // The author was pressed: the view closes and its page opens
  onOpenArtist: (uid: string) => void
  // A story or game of "Aparece en..." was pressed: the view closes and it opens
  onOpenStory: (id: string) => void
  onOpenMiniGame: (id: string) => void
}

// Under the character view: the name of the character, its author (opens its page), its likes, "Hacer mi versión"
// and "Aparece en..." (the stories and games that show it)
export function CharacterViewInfo({ characterId, onMakeVersion, onOpenArtist, onOpenStory, onOpenMiniGame }: Props) {
  const [character, setCharacter] = useState<WorkMeta | null>(null)
  const [showAppearances, setShowAppearances] = useState(false)
  const { uid } = useHomeActions()
  const author = useUsername(character?.userID ?? '')

  useEffect(() => {
    let current = true
    setCharacter(null)
    setShowAppearances(false)
    findWork('characters', characterId)
      .then((found) => current && setCharacter(found))
      .catch((e) => console.error('Could not load the character', e))
    return () => {
      current = false
    }
  }, [characterId])

  if (!character) return null

  return (
    <div className="character-view-info">
      <div className="character-view-head">
        <h2 className="character-view-title">{character.name.trim() || 'Sin nombre'}</h2>
        <LikeButton kind="characters" workId={character.id} likes={character.likes} className="story-info-likes" />
      </div>

      <button type="button" className="character-view-author" onClick={() => onOpenArtist(character.userID)}>
        <UserAvatar uid={character.userID} name={author} className="character-view-avatar" />
        <span className="character-view-by">
          por <strong>{author || 'Artista'}</strong>
        </span>
      </button>

      {character.userID !== uid && <MakeMyVersionLink prominent onClick={onMakeVersion} />}

      <button
        type="button"
        className="button button-nav make-version-button"
        aria-expanded={showAppearances}
        onClick={() => setShowAppearances((v) => !v)}
      >
        Aparece en...
      </button>
      {showAppearances && (
        <CharacterAppearances characterId={character.id} onOpenStory={onOpenStory} onOpenMiniGame={onOpenMiniGame} />
      )}
    </div>
  )
}
