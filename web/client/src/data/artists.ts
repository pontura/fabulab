import { get, ref, update } from 'firebase/database'
import { db } from '../firebase'

// The public list of artists (the users, called "artists" from now on):
//   artists/{uid} = { username, likes }
// users/{uid} is not public (it has the email): each artist writes its own name here when it signs in or up
export interface ArtistMeta {
  id: string
  name: string
  likes: number
}

// All the artists with a name, the most liked first (then by name)
export async function loadArtists(): Promise<ArtistMeta[]> {
  const snapshot = await get(ref(db, 'artists'))
  const value = snapshot.val()
  if (!value || typeof value !== 'object') return []
  const artists: ArtistMeta[] = []
  for (const [id, entry] of Object.entries(value as Record<string, unknown>)) {
    if (!entry || typeof entry !== 'object') continue
    const { username, likes } = entry as { username?: unknown; likes?: unknown }
    if (typeof username !== 'string' || username.trim() === '') continue
    artists.push({ id, name: username, likes: Math.max(0, Number(likes) || 0) })
  }
  return artists.sort((a, b) => b.likes - a.likes || a.name.localeCompare(b.name, 'es'))
}

// Keeps the public name of the artist like the one of its profile (its likes are kept)
export async function syncArtist(uid: string, username: string): Promise<void> {
  const name = username.trim()
  if (!name) return
  const current = await get(ref(db, `artists/${uid}/username`))
  if (current.val() !== name) await update(ref(db, `artists/${uid}`), { username: name })
}
