import { useEffect, useRef } from 'react'
import { RemoteImage } from '../common/RemoteImage'
import { imageUrl } from '../data/images'
import type { MiniGameMeta } from '../data/minigames'

interface Props {
  // The end of the level was reached (else the game was lost)
  won: boolean
  // Other minigames to play. null: still loading
  games: MiniGameMeta[] | null
  onPlay: (id: string) => void
  onReplay: () => void
}

// Shown over the game when it ended (after its final story): other minigames to play and a big button to play
// this one again. It takes the square of the game
export function MiniGameEndScreen({ won, games, onPlay, onReplay }: Props) {
  const replayButton = useRef<HTMLButtonElement>(null)

  // Enter or Space plays again at once
  useEffect(() => {
    replayButton.current?.focus()
  }, [])

  return (
    <div className="player-frame is-game minigame-end" role="dialog" aria-label="Fin del juego">
      {(games === null || games.length > 0) && (
        <>
          <h2 className="minigame-end-title">¡Probá estos juegos!</h2>
          <ul className="minigame-end-games">
            {(games ?? []).map((g) => (
              <li key={g.id}>
                <button type="button" className="minigame-end-game" onClick={() => onPlay(g.id)}>
                  <RemoteImage
                    className="minigame-end-thumb"
                    load={() => imageUrl(g.userID, 'minigames', g.id)}
                    alt=""
                  />
                  <span className="minigame-end-name">{g.name || 'Sin nombre'}</span>
                  {g.likes > 0 && (
                    <span className="minigame-end-likes" aria-label={`${g.likes} me gusta`}>
                      ♥ {g.likes}
                    </span>
                  )}
                </button>
              </li>
            ))}
          </ul>
        </>
      )}
      <button ref={replayButton} type="button" className="minigame-end-replay" onClick={onReplay}>
        {won ? '¿Querés jugar otra vez?' : '¿Querés intentarlo de nuevo?'}
      </button>
    </div>
  )
}
