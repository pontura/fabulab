import { get, ref } from 'firebase/database'
import { asset } from '../common/asset'
import { db } from '../firebase'
import { imageUrl } from './images'
import { findStory } from './stories'

// games/{id} (GameData of GamesManager in the app): the story games, like "¿Cómo termina?". Each one has template
// stories (the keys of ids) that the user finishes; the editor opens the first one
export interface StoryGameMeta {
  id: string
  name: string
  description: string
  // The first template story: the game opens with it
  firstStoryId: string
  // storyGameTag, so the search of the games filters them like the minigames
  tags: string[]
}

// The tag of the story games in the search of the games (next to the ones of the mechanics of the minigames)
export const storyGameTag = { id: 'storygame', name: 'Historias' }

interface ServerGameData {
  section?: string
  title?: string
  description?: string
  show?: boolean | string
  ids?: Record<string, unknown>
}

// Their pictures are in the app (GamesManager.thumbnails), copied to public/images/games
const localThumbs: Record<string, string> = {
  como_termina: 'images/games/como_termina.jpg',
  que_historia_hago: 'images/games/que_historia_hago.jpg',
}

let cache: Promise<StoryGameMeta[]> | null = null

// The story games shown in the app (section "stories", show), as the home of the app (AllStoriesScreen)
export function loadStoryGames(): Promise<StoryGameMeta[]> {
  if (!cache)
    cache = fetchAll().catch((error) => {
      cache = null // a failed load can be retried
      throw error
    })
  return cache
}

// Its picture: the one of the app or, for a game without one, the one of its first story
export async function storyGameThumb(game: StoryGameMeta): Promise<string | null> {
  const local = localThumbs[game.id]
  if (local) return asset(local)
  const story = await findStory(game.firstStoryId)
  return story ? imageUrl(story.userID, 'stories', story.id) : null
}

async function fetchAll(): Promise<StoryGameMeta[]> {
  const snapshot = await get(ref(db, 'games'))
  if (!snapshot.exists()) return []
  const values = snapshot.val() as Record<string, ServerGameData | null>
  return Object.entries(values)
    .filter((entry): entry is [string, ServerGameData] => entry[1] !== null && typeof entry[1] === 'object')
    .filter(([, g]) => g.section === 'stories' && (g.show === true || g.show === 'true'))
    .map(([id, g]) => ({
      id,
      name: g.title ?? '',
      description: g.description ?? '',
      firstStoryId: g.ids ? (Object.keys(g.ids)[0] ?? '') : '',
      tags: [storyGameTag.id],
    }))
    .filter((g) => g.firstStoryId !== '')
}
