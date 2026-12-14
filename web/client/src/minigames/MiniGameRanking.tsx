import { useEffect, useState } from 'react'
import { UserAvatar, useUsername } from '../common/UserAvatar'
import { loadRanking, type HiScoreResult, type RankingEntry } from '../data/minigameScores'
import { auth } from '../firebase'

// How many users the ranking shows
const SIZE = 10

// Same as the CSS of .minigame-ranking (and .story-info): the windows where the player leaves a column free
const WIDE = '(min-aspect-ratio: 17/10)'

interface Props {
  // The id the scores of the minigame are kept with
  gameId: string
  // The best score of the user. null: none yet. undefined: not known yet
  best: number | null | undefined
  // The last game, while its message is shown
  result: HiScoreResult | null
  // Changes when the ranking has to be read again (the user beat their best score)
  version: number
}

// Next to the minigame being played: the best score of the user, what the last game did, and the best scores of
// everyone. Wide windows show it in the column at the right of the player; elsewhere it is over the game, folded
// (only the best score of the user) until it is opened
export function MiniGameRanking({ gameId, best, result, version }: Props) {
  const uid = auth.currentUser?.uid ?? ''
  // Guests play without saving scores: they see the ranking, not a record of their own
  const isGuest = auth.currentUser?.isAnonymous ?? true
  const [entries, setEntries] = useState<RankingEntry[] | null>(null)
  const [expanded, setExpanded] = useState(() => window.matchMedia(WIDE).matches)

  useEffect(() => {
    let current = true
    loadRanking(gameId, SIZE)
      .then((list) => current && setEntries(list))
      .catch((e) => console.error('Could not load the ranking', e))
    return () => {
      current = false
    }
  }, [gameId, version])

  const isRanked = entries?.some((e) => e.uid === uid) ?? false

  return (
    <aside
      className={`minigame-ranking ${expanded ? 'is-expanded' : ''} ${result?.improved ? 'is-new' : ''}`}
      aria-label="Récords del juego"
    >
      <div className="minigame-ranking-head">
        {isGuest ? (
          <div className="minigame-hiscore">
            <span className="minigame-hiscore-label">Ingresá para guardar tus récords</span>
          </div>
        ) : (
          <div className="minigame-hiscore">
            <span className="minigame-hiscore-label">Tu récord</span>
            <strong className="minigame-hiscore-value">{best === undefined ? '…' : (best ?? '—')}</strong>
          </div>
        )}
        <button
          type="button"
          className="story-info-toggle minigame-ranking-toggle"
          onClick={() => setExpanded((v) => !v)}
          aria-expanded={expanded}
          aria-label={expanded ? 'Ocultar el ranking' : 'Ver el ranking'}
        >
          <svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true">
            <path d="M6 15l6-6 6 6" fill="none" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" strokeLinejoin="round" />
          </svg>
        </button>
      </div>

      {/* Always there, so screen readers announce each new message */}
      <p className="minigame-hiscore-result" aria-live="polite">
        {result ? describe(result) : ''}
      </p>

      {/* Folded: hidden by the CSS (always shown in wide windows) */}
      <div className="minigame-ranking-body">
        <h3 className="story-info-subtitle">Ranking</h3>
        {entries !== null && entries.length === 0 && (
          <p className="minigame-ranking-note">Todavía nadie tiene récord. ¡Sé el primero!</p>
        )}
        {entries !== null && entries.length > 0 && (
          <ol className="minigame-ranking-list">
            {entries.map((entry) => (
              <RankingRow
                key={entry.uid}
                // Same score, same place
                position={entries.findIndex((e) => e.score === entry.score) + 1}
                entry={entry}
                isMe={entry.uid === uid}
              />
            ))}
          </ol>
        )}
        {entries !== null && !isGuest && !isRanked && typeof best === 'number' && (
          <p className="minigame-ranking-note">Tu récord todavía no entra entre los {SIZE} mejores.</p>
        )}
      </div>
    </aside>
  )
}

function RankingRow({ position, entry, isMe }: { position: number; entry: RankingEntry; isMe: boolean }) {
  const name = useUsername(entry.uid)
  return (
    <li className={`minigame-ranking-row ${isMe ? 'is-me' : ''}`}>
      <span className="minigame-ranking-position">{position}</span>
      <UserAvatar uid={entry.uid} name={name} className="minigame-ranking-avatar" />
      <span className="minigame-ranking-name">{isMe ? `${name || 'Vos'} (vos)` : name || 'Usuario'}</span>
      <span className="minigame-ranking-score">{entry.score}</span>
    </li>
  )
}

function describe({ score, previous, improved, best }: HiScoreResult): string {
  if (improved) return previous === null ? `¡Primer récord: ${score}!` : `¡Nuevo récord! Superaste tus ${previous}.`
  return `Hiciste ${score}. Tu récord sigue siendo ${best}.`
}
