import { get, ref, runTransaction, set } from 'firebase/database'
import { db } from '../firebase'

// Likes, as the app does them (UserData.OnLikeUpdate, FirebaseFabulabDBManager):
//   users/{uid}/likes/{workId} = ""       the works the user liked (only once each)
//   metadata/{kind}/{workId}/likes       how many likes the work has, changed with a transaction (never below 0)
// Artists (web only):
//   users/{uid}/likedArtists/{artistId} = ""   the artists the user liked
//   artists/{artistId}/likes                   how many likes the artist has
export type LikeKind = 'stories' | 'characters' | 'so' | 'minigames' | 'artists'

// The ids of the works and artists the user liked (work ids and artist ids never collide)
export async function loadLikedIds(uid: string): Promise<Set<string>> {
  const [works, artists] = await Promise.all([
    get(ref(db, `users/${uid}/likes`)),
    get(ref(db, `users/${uid}/likedArtists`)),
  ])
  return new Set([...keysOf(works.val()), ...keysOf(artists.val())])
}

function keysOf(value: unknown): string[] {
  return value && typeof value === 'object' ? Object.keys(value) : []
}

// Likes a work or an artist (like: true) or takes the like back. The caller makes sure it is not liked twice
export async function setLike(kind: LikeKind, id: string, uid: string, like: boolean): Promise<void> {
  const isArtist = kind === 'artists'
  await set(ref(db, isArtist ? `users/${uid}/likedArtists/${id}` : `users/${uid}/likes/${id}`), like ? '' : null)
  await runTransaction(ref(db, isArtist ? `artists/${id}/likes` : `metadata/${kind}/${id}/likes`), (current) => {
    const count = Number(current) || 0
    return like ? count + 1 : Math.max(0, count - 1)
  })
}
