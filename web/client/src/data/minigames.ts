import { get, ref } from 'firebase/database'
import { db } from '../firebase'
import { parseCreators } from './creators'
import { byNewest } from './timestamps'

// metadata/minigames/{id} (MiniGameMetaData in the app). Their thumbnail: images/{userID}/minigames/{id}.jpg
export interface MiniGameMeta {
  id: string
  name: string
  userID: string
  // The game that plays it (MiniGame.Id in Unity, ex: runner)
  mechanic: string
  isPublic: boolean
  timestamp: string
  // The minigame it was copied from
  sourceId: string
  // An original of Fabulab, the model the users copy
  isOfficial: boolean
  // The users that made it, the one that modified it last at the end
  creators: string[]
  // How many users liked it (metadata/minigames/{id}/likes, see likes.ts)
  likes: number
}

interface ServerMiniGameMeta {
  likes?: number | string
  isOfficial?: boolean | string
  name?: string
  userID?: string
  mechanic?: string
  isPublic?: boolean | string
  timestamp?: string
  sourceId?: string
  creators?: unknown
}

let cache: Promise<MiniGameMeta[]> | null = null

function loadAll(): Promise<MiniGameMeta[]> {
  if (!cache)
    cache = fetchAll().catch((error) => {
      cache = null // a failed load can be retried
      throw error
    })
  return cache
}

// After the editor changed something
export function invalidateMiniGames() {
  cache = null
}

// The most liked first; with the same likes, the newest first
function byLikes(a: MiniGameMeta, b: MiniGameMeta): number {
  return b.likes - a.likes || byNewest(a, b)
}

// All the minigames, public and private (who sees what is up to the caller)
export function loadAllMiniGames(): Promise<MiniGameMeta[]> {
  return loadAll()
}

// The originals of Fabulab (public), the most liked first
export function loadOfficialMiniGames(): Promise<MiniGameMeta[]> {
  return loadAll().then((all) => all.filter((g) => g.isOfficial && g.isPublic).sort(byLikes))
}

// The public versions made by the users, the most liked first
export function loadCommunityMiniGames(): Promise<MiniGameMeta[]> {
  return loadAll().then((all) => all.filter((g) => !g.isOfficial && g.isPublic).sort(byLikes))
}

// One minigame by its id (null: there is none, ex: the id of a mechanic like runner)
export function findMiniGame(id: string): Promise<MiniGameMeta | null> {
  return loadAll().then((all) => all.find((g) => g.id === id) ?? null)
}

// The version each of its creators made, by uid: going back through the minigames it was copied from (sourceId),
// the latest one of each user. The user of the minigame itself is not in it (it is the one being played)
export function loadCreatorVersions(game: MiniGameMeta): Promise<Record<string, string>> {
  return loadAll().then((all) => {
    const byId = new Map(all.map((g) => [g.id, g]))
    const versions: Record<string, string> = {}
    const seen = new Set<string>([game.id])
    let source = game.sourceId ? byId.get(game.sourceId) : undefined
    while (source && !seen.has(source.id)) {
      seen.add(source.id)
      if (source.userID && source.userID !== game.userID && !(source.userID in versions))
        versions[source.userID] = source.id
      source = source.sourceId ? byId.get(source.sourceId) : undefined
    }
    return versions
  })
}

// The minigames of a user, also the private ones, the newest first
export function loadUserMiniGames(uid: string): Promise<MiniGameMeta[]> {
  return loadAll().then((all) => all.filter((g) => g.userID === uid).sort(byNewest))
}

async function fetchAll(): Promise<MiniGameMeta[]> {
  const snapshot = await get(ref(db, 'metadata/minigames'))
  if (!snapshot.exists()) return []
  const values = snapshot.val() as Record<string, ServerMiniGameMeta | null>
  return Object.entries(values)
    .filter((entry): entry is [string, ServerMiniGameMeta] => entry[1] !== null && typeof entry[1] === 'object')
    .map(([id, v]) => ({
      id,
      name: v.name ?? '',
      userID: v.userID ?? '',
      mechanic: v.mechanic ?? '',
      isPublic: v.isPublic === true || v.isPublic === 'true',
      timestamp: v.timestamp ?? '',
      sourceId: v.sourceId ?? '',
      isOfficial: v.isOfficial === true || v.isOfficial === 'true',
      creators: parseCreators(v.creators),
      likes: Number(v.likes) || 0,
    }))
}
