import { UserAvatar, useUsername } from '../common/UserAvatar'
import { timeValue } from '../data/timestamps'

interface Props {
  // The users that made the work, in the order they last modified it (the last one modified it last)
  creators: string[]
  // When it was modified last (by the last creator). The others have no date saved
  timestamp?: string
  // Pressing one opens its page. Without it, they are only shown
  onOpenUser?: (uid: string) => void
  // The version each creator made (uid -> id of the work): a "Jugar" button next to the ones that have one
  versions?: Record<string, string>
  onPlay?: (id: string) => void
}

// Everyone that took part in a work, the last one first: picture, name and what it did (CreatorsDialog, the player)
export function CreatorsList({ creators, timestamp, onOpenUser, versions, onPlay }: Props) {
  const date = formatDate(timestamp)
  const last = creators.length - 1
  return (
    <ol className="creators-list">
      {creators
        .map((uid, index) => ({ uid, index }))
        .reverse()
        .map(({ uid, index }) => {
          const version = versions?.[uid]
          return (
            <CreatorRow
              key={uid}
              uid={uid}
              detail={detailOf(index, last, date)}
              onOpen={onOpenUser}
              onPlay={version && onPlay ? () => onPlay(version) : undefined}
            />
          )
        })}
    </ol>
  )
}

interface RowProps {
  uid: string
  detail: string
  onOpen?: (uid: string) => void
  // Plays the version this creator made
  onPlay?: () => void
}

function CreatorRow({ uid, detail, onOpen, onPlay }: RowProps) {
  const name = useUsername(uid)
  const content = (
    <>
      <UserAvatar uid={uid} name={name} className="creators-avatar" />
      <span className="creators-text">
        <span className="creators-name">{name || 'Usuario'}</span>
        <span className="creators-role">{detail}</span>
      </span>
    </>
  )
  return (
    <li className="creators-row">
      {onOpen ? (
        <button
          type="button"
          className="creators-link"
          onClick={() => onOpen(uid)}
          aria-label={`Ver la página de ${name || 'este usuario'}`}
        >
          {content}
        </button>
      ) : (
        content
      )}
      {onPlay && (
        <button
          type="button"
          className="button creators-play"
          onClick={onPlay}
          aria-label={`Jugar la versión de ${name || 'este usuario'}`}
        >
          Jugar
        </button>
      )}
    </li>
  )
}

// What each one did. The date saved is the one of the last modification, so only the last one shows it
function detailOf(index: number, last: number, date: string): string {
  if (index === last) {
    if (last === 0) return date ? `Autor · modificada el ${date}` : 'Autor'
    return date ? `Última modificación · ${date}` : 'Última modificación'
  }
  return index === 0 ? 'Creó la obra' : 'Participó'
}

function formatDate(timestamp?: string): string {
  const value = timestamp ? timeValue(timestamp) : 0
  if (!value) return ''
  return new Date(value).toLocaleDateString('es-AR', { day: 'numeric', month: 'long', year: 'numeric' })
}
