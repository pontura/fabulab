import { get, limitToLast, orderByChild, query, ref } from 'firebase/database'
import { db } from '../firebase'
import { timeValue } from './timestamps'

// minigameScores/{gameId}/{uid} = { score, timestamp }: the best score of each user in each minigame.
// Unity saves it at the end of each game (MiniGamesData.SaveHiScore)

// The best score of a user in a minigame. null: none yet
export async function loadHiScore(gameId: string, uid: string): Promise<number | null> {
  const snapshot = await get(ref(db, `minigameScores/${gameId}/${uid}/score`))
  const value: unknown = snapshot.val()
  return typeof value === 'number' ? value : null
}

export interface RankingEntry {
  uid: string
  score: number
  // When the user made it
  timestamp: string
}

// The best scores of a minigame, the highest first. Ties: who made it first goes first
export async function loadRanking(gameId: string, size: number): Promise<RankingEntry[]> {
  const path = ref(db, `minigameScores/${gameId}`)
  let snapshot
  try {
    snapshot = await get(query(path, orderByChild('score'), limitToLast(size)))
  } catch (e) {
    // The query needs ".indexOn": ["score"] in the rules of the database: without it, every score is read
    console.warn('The ranking query failed, reading every score', e)
    snapshot = await get(path)
  }
  const entries: RankingEntry[] = []
  snapshot.forEach((child) => {
    const value = child.val() as { score?: unknown; timestamp?: unknown } | null
    if (child.key && typeof value?.score === 'number')
      entries.push({ uid: child.key, score: value.score, timestamp: typeof value.timestamp === 'string' ? value.timestamp : '' })
  })
  return entries.sort((a, b) => b.score - a.score || timeValue(a.timestamp) - timeValue(b.timestamp)).slice(0, size)
}

// What Unity tells after each game (HiScoreResult)
export interface HiScoreResult {
  game: string
  score: number
  // The best one before this game (null: there was none)
  previous: number | null
  // The score is the new best one
  improved: boolean
  best: number
}
