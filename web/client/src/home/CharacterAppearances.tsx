import { useEffect, useState } from 'react'
import { RemoteImage } from '../common/RemoteImage'
import { loadAppearances, type Appearances } from '../data/appearances'
import { imageUrl, type ImageFolder } from '../data/images'

interface Props {
  characterId: string
  onOpenStory: (id: string) => void
  onOpenMiniGame: (id: string) => void
}

// "Aparece en...": the public stories and games where the character appears, each one opens when pressed
export function CharacterAppearances({ characterId, onOpenStory, onOpenMiniGame }: Props) {
  const [appearances, setAppearances] = useState<Appearances | null>(null)
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    let current = true
    setAppearances(null)
    setFailed(false)
    loadAppearances(characterId)
      .then((found) => current && setAppearances(found))
      .catch((e) => {
        console.error('Could not load where the character appears', e)
        if (current) setFailed(true)
      })
    return () => {
      current = false
    }
  }, [characterId])

  if (failed) return <p className="appearances-message">No se pudo buscar dónde aparece.</p>
  if (!appearances) return <p className="appearances-message">Buscando…</p>

  const items = [
    ...appearances.minigames.map((g) => ({ ...g, folder: 'minigames' as ImageFolder, kind: 'Juego', open: onOpenMiniGame })),
    ...appearances.stories.map((s) => ({ ...s, folder: 'stories' as ImageFolder, kind: 'Historia', open: onOpenStory })),
  ]
  if (items.length === 0)
    return <p className="appearances-message">Todavía no aparece en ningún juego ni historia publicada.</p>

  return (
    <ul className="appearances">
      {items.map((item) => (
        <li key={item.folder + item.id}>
          <button type="button" className="appearance" onClick={() => item.open(item.id)}>
            <RemoteImage
              className="appearance-thumb"
              load={() => imageUrl(item.userID, item.folder, item.id)}
              alt=""
            />
            <span className="appearance-text">
              <span className="appearance-name">{item.name.trim() || 'Sin nombre'}</span>
              <span className="appearance-kind">{item.kind}</span>
            </span>
          </button>
        </li>
      ))}
    </ul>
  )
}
