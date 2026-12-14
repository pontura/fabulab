import { useCallback, useEffect, useState } from 'react'
import { asset } from '../common/asset'
import { UnityAppOverlay } from '../common/UnityAppOverlay'
import { loadHiScore, type HiScoreResult } from '../data/minigameScores'
import { auth } from '../firebase'
import { WorkInfoPanel } from '../player/WorkInfoPanel'
import { MiniGameRanking } from './MiniGameRanking'

// The minigames are played in the Unity WebGL build of the editor (scene Editor: ?game= makes it play instead of
// edit, WebEditorController). By default it is served by this site from public/editor
const MINIGAMES_URL = import.meta.env.VITE_MINIGAMES_URL || asset('editor/index.html')

// Seconds the message of the last game stays under the best score
const RESULT_SECONDS = 8

const texts = {
  missing: 'Los juegos todavía no están publicados.',
  error: 'No pudimos abrir este juego.',
  signedOut: 'Tenés que ingresar para jugar.',
}

interface Props {
  // The minigame to play (its id in metadata/minigames, or a mechanic like runner). null: closed
  gameId: string | null
  onClose: () => void
  // Plays another minigame instead (ex: the version of one of the creators of this one)
  onPlay?: (id: string) => void
}

// Anyone plays them, guests too (as the anonymous user of the session: Unity does not save their scores, and the
// ranking asks them to sign in to be in it). Each opening loads Unity again
export function MiniGamesOverlay({ gameId, onClose, onPlay }: Props) {
  // The id the best scores are kept with, told by Unity when the game opens (a mechanic opens its original)
  const [scoreGame, setScoreGame] = useState<string | null>(null)
  // The best score of the user. undefined: not known yet
  const [best, setBest] = useState<number | null | undefined>(undefined)
  // The last game, while its message is shown
  const [result, setResult] = useState<HiScoreResult | null>(null)
  // Read the ranking again: the user beat their best score
  const [rankingVersion, setRankingVersion] = useState(0)

  useEffect(() => {
    setScoreGame(null)
    setBest(undefined)
    setResult(null)
  }, [gameId])

  useEffect(() => {
    const user = auth.currentUser
    if (!scoreGame || !user) return
    // A guest has no scores saved
    if (user.isAnonymous) {
      setBest(null)
      return
    }
    const uid = user.uid
    let current = true
    loadHiScore(scoreGame, uid)
      .then((value) => current && setBest((known) => (known === undefined ? value : known)))
      .catch((e) => console.error('Could not load the best score', e))
    return () => {
      current = false
    }
  }, [scoreGame])

  useEffect(() => {
    if (!result) return
    const timer = window.setTimeout(() => setResult(null), RESULT_SECONDS * 1000)
    return () => window.clearTimeout(timer)
  }, [result])

  const onMessage = useCallback((event: string, payload: unknown) => {
    if (event === 'opened') {
      const game = (payload as { game?: string } | null)?.game
      if (game) setScoreGame(game)
    } else if (event === 'hiscore') {
      const r = payload as HiScoreResult
      setBest(r.best)
      setResult(r)
      // Unity tells it once the new best score is saved
      if (r.improved) setRankingVersion((v) => v + 1)
    }
  }, [])

  return (
    <UnityAppOverlay
      url={gameId ? `${MINIGAMES_URL}?game=${encodeURIComponent(gameId)}` : null}
      source="fabulab-minigames"
      label="Juegos"
      texts={texts}
      onClose={onClose}
      onMessage={onMessage}
      layout="player"
      allowGuests
      info={
        gameId && (
          <>
            <WorkInfoPanel kind="minigame" workId={gameId} onCloseForEditor={onClose} onPlay={onPlay} />
            {scoreGame && <MiniGameRanking gameId={scoreGame} best={best} result={result} version={rankingVersion} />}
          </>
        )
      }
    />
  )
}
