import { loadAllMiniGames, type MiniGameMeta } from './minigames'
import { loadAllStories, type StoryMeta } from './stories'

// Where a character appears: the public stories and minigames that show it. Each one carries a copy of every
// character it shows, by the id of the original (storyAssets/{author}/{storyId}/characters and
// minigames/{author}/{id}/works/characters), so only the ids of those copies are read, with the shallow read of the
// REST API (the copies themselves are big). Works saved before the copies existed have none: they are not found
export interface Appearances {
  stories: StoryMeta[]
  minigames: MiniGameMeta[]
}

const databaseUrl = String(import.meta.env.VITE_FIREBASE_DATABASE_URL ?? '').replace(/\/$/, '')

// The ids of the characters each work shows, by its path: loaded once per visit
const characterIds = new Map<string, Promise<Set<string>>>()

function loadCharacterIds(path: string): Promise<Set<string>> {
  let ids = characterIds.get(path)
  if (!ids) {
    ids = fetch(`${databaseUrl}/${path}.json?shallow=true`)
      .then((response) => (response.ok ? response.json() : null))
      .then((keys: unknown) => new Set(keys && typeof keys === 'object' ? Object.keys(keys) : []))
      .catch((error) => {
        characterIds.delete(path) // a failed load can be retried
        console.error('Could not load the characters of ' + path, error)
        return new Set<string>()
      })
    characterIds.set(path, ids)
  }
  return ids
}

async function showsCharacter(path: string, characterId: string): Promise<boolean> {
  return (await loadCharacterIds(path)).has(characterId)
}

// The public stories and minigames where the character appears, the most liked first
export async function loadAppearances(characterId: string): Promise<Appearances> {
  const [stories, minigames] = await Promise.all([loadAllStories(), loadAllMiniGames()])
  const publicStories = stories.filter((s) => s.isPublic && s.userID)
  const publicGames = minigames.filter((g) => g.isPublic && g.userID)
  const [storyHits, gameHits] = await Promise.all([
    Promise.all(publicStories.map((s) => showsCharacter(`storyAssets/${s.userID}/${s.id}/characters`, characterId))),
    Promise.all(publicGames.map((g) => showsCharacter(`minigames/${g.userID}/${g.id}/works/characters`, characterId))),
  ])
  return {
    stories: publicStories.filter((_, i) => storyHits[i]).sort((a, b) => b.likes - a.likes),
    minigames: publicGames.filter((_, i) => gameHits[i]).sort((a, b) => b.likes - a.likes),
  }
}
