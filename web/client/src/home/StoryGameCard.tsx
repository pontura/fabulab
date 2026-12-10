import { useCallback } from 'react'
import { RemoteImage } from '../common/RemoteImage'
import { storyGameThumb, type StoryGameMeta } from '../data/storyGames'

interface Props {
  game: StoryGameMeta
  onPlay: () => void
}

// Card of a story game (ex: "¿Cómo termina?"): its picture, name and what it is about. Pressing it plays it
export function StoryGameCard({ game, onPlay }: Props) {
  const loadThumb = useCallback(() => storyGameThumb(game), [game])
  const title = game.name.trim() || 'Juego de historias'
  return (
    <article className="story-card">
      <div className="story-thumb-frame">
        <button type="button" className="story-thumb" onClick={onPlay} aria-label={`Jugar ${title}`}>
          <RemoteImage load={loadThumb} alt={title} />
          <span className="story-play" aria-hidden="true">
            <svg viewBox="0 0 24 24" width="30" height="30">
              <path fill="currentColor" d="M8 5.5v13l11-6.5z" />
            </svg>
          </span>
        </button>
      </div>
      <h3 className="story-title">{title}</h3>
      {game.description && <p className="card-description">{game.description}</p>}
    </article>
  )
}
