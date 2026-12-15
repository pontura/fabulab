import { useEffect, useMemo, type ReactNode } from 'react'
import { UserAvatar, useUsername } from '../common/UserAvatar'
import { loadAllMiniGames, type MiniGameMeta } from '../data/minigames'
import { loadAllStories, type StoryMeta } from '../data/stories'
import { loadAllWorks, ObjectType, type WorkMeta } from '../data/works'
import { CardSection } from './CardSection'
import { useHomeActions } from './HomeActions'
import { WorkCard } from './WorkCard'

// The most liked first
const byLikes = <T extends { likes: number }>(items: T[]) => [...items].sort((a, b) => b.likes - a.likes)

interface Props {
  uid: string
  // The same cards as the public lists of the home. showPrivacy: "Privado" on the private ones (own page)
  renderMiniGame: (game: MiniGameMeta, showPrivacy?: boolean) => ReactNode
  renderStory: (story: StoryMeta, showPrivacy?: boolean) => ReactNode
}

interface Listed {
  userID: string
  creators: string[]
  isPublic: boolean
}

// Made by the user: its author, or one of the ones that modified it. Only the public ones, but on its own page also
// the private works it is the author of
function madeBy<T extends Listed>(uid: string, own: boolean) {
  return (items: T[]) =>
    items.filter(
      (item) => (item.isPublic || (own && item.userID === uid)) && (item.userID === uid || item.creators.includes(uid)),
    )
}

const itemKey = (item: { id: string }) => item.id

// The page of a user (?user=<uid>): its picture, name and everything public it made or took part in. Its own page
// ("Mi página") shows also its private works
export function UserPage({ uid, renderMiniGame, renderStory }: Props) {
  const name = useUsername(uid)
  const { uid: signedIn } = useHomeActions()
  const own = signedIn === uid

  // A new page: from the top
  useEffect(() => {
    window.scrollTo(0, 0)
  }, [uid])

  // Stable per user: CardSection loads again when its loader changes
  const loaders = useMemo(() => {
    const works = (kind: 'characters' | 'so', type?: number) => () =>
      loadAllWorks(kind)
        .then((all) => (type === undefined ? all : all.filter((w) => w.type === type)))
        .then(madeBy<WorkMeta>(uid, own))
        .then(byLikes)
    return {
      games: () => loadAllMiniGames().then(madeBy<MiniGameMeta>(uid, own)).then(byLikes),
      // Not the stories of the story games (tagged "games"), like the home
      stories: () =>
        loadAllStories()
          .then((all) => all.filter((s) => !s.tags.includes('games')))
          .then(madeBy<StoryMeta>(uid, own))
          .then(byLikes),
      characters: works('characters'),
      objects: works('so', ObjectType.generic),
      backgrounds: works('so', ObjectType.background),
    }
  }, [uid, own])

  return (
    <>
      <div className="user-page-header">
        <UserAvatar uid={uid} name={name} className="user-page-avatar" />
        <h1 className="user-page-name">{name || 'Artista'}</h1>
      </div>

      <CardSection
        title="Juegos"
        load={loaders.games}
        getKey={itemKey}
        renderCard={(game) => renderMiniGame(game, own)}
        emptyMessage={own ? 'Todavía no hiciste juegos.' : 'Todavía no publicó juegos.'}
      />
      <CardSection
        title="Historias"
        load={loaders.stories}
        getKey={itemKey}
        renderCard={(story) => renderStory(story, own)}
        emptyMessage={own ? 'Todavía no hiciste historias.' : 'Todavía no publicó historias.'}
      />
      <CardSection
        title="Personajes"
        load={loaders.characters}
        getKey={itemKey}
        renderCard={(c) => <WorkCard {...c} folder="characters" showPrivacy={own} />}
        emptyMessage={own ? 'Todavía no hiciste personajes.' : 'Todavía no publicó personajes.'}
      />
      <CardSection
        title="Fondos"
        load={loaders.backgrounds}
        getKey={itemKey}
        renderCard={(o) => <WorkCard {...o} folder="so" showPrivacy={own} />}
        emptyMessage={own ? 'Todavía no hiciste fondos.' : 'Todavía no publicó fondos.'}
      />
      <CardSection
        title="Objetos"
        load={loaders.objects}
        getKey={itemKey}
        renderCard={(o) => <WorkCard {...o} folder="so" showPrivacy={own} />}
        emptyMessage={own ? 'Todavía no hiciste objetos.' : 'Todavía no publicó objetos.'}
      />
    </>
  )
}
