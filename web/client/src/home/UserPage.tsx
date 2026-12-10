import { useEffect, useMemo, type ReactNode } from 'react'
import { UserAvatar, useUsername } from '../common/UserAvatar'
import { loadCommunityMiniGames, loadOfficialMiniGames, type MiniGameMeta } from '../data/minigames'
import { loadFeaturedStories, type StoryMeta } from '../data/stories'
import { loadPublicWorks, ObjectType, type WorkMeta } from '../data/works'
import { CardSection } from './CardSection'
import { WorkCard } from './WorkCard'

interface Props {
  uid: string
  // The same cards as the public lists of the home
  renderMiniGame: (game: MiniGameMeta) => ReactNode
  renderStory: (story: StoryMeta) => ReactNode
}

// Made by the user: its author, or one of the ones that modified it
function madeBy<T extends { userID: string; creators: string[] }>(uid: string) {
  return (items: T[]) => items.filter((item) => item.userID === uid || item.creators.includes(uid))
}

const itemKey = (item: { id: string }) => item.id

// The page of a user (?user=<uid>): its picture, name and everything public it made or took part in
export function UserPage({ uid, renderMiniGame, renderStory }: Props) {
  const name = useUsername(uid)

  // A new page: from the top
  useEffect(() => {
    window.scrollTo(0, 0)
  }, [uid])

  // Stable per user: CardSection loads again when its loader changes
  const loaders = useMemo(() => {
    const works = (kind: 'characters' | 'so', type?: number) => () =>
      loadPublicWorks(kind)
        .then((all) => (type === undefined ? all : all.filter((w) => w.type === type)))
        .then(madeBy<WorkMeta>(uid))
    return {
      games: () =>
        Promise.all([loadOfficialMiniGames(), loadCommunityMiniGames()])
          .then(([official, community]) => [...official, ...community])
          .then(madeBy<MiniGameMeta>(uid)),
      stories: () => loadFeaturedStories().then(madeBy<StoryMeta>(uid)),
      characters: works('characters'),
      objects: works('so', ObjectType.generic),
      backgrounds: works('so', ObjectType.background),
    }
  }, [uid])

  return (
    <>
      <div className="user-page-header">
        <UserAvatar uid={uid} name={name} className="user-page-avatar" />
        <h1 className="user-page-name">{name || 'Usuario'}</h1>
      </div>

      <CardSection
        title="Juegos"
        load={loaders.games}
        getKey={itemKey}
        renderCard={renderMiniGame}
        emptyMessage="Todavía no publicó juegos."
      />
      <CardSection
        title="Historias"
        load={loaders.stories}
        getKey={itemKey}
        renderCard={renderStory}
        emptyMessage="Todavía no publicó historias."
      />
      <CardSection
        title="Personajes"
        load={loaders.characters}
        getKey={itemKey}
        renderCard={(c) => <WorkCard {...c} folder="characters" />}
        emptyMessage="Todavía no publicó personajes."
      />
      <CardSection
        title="Fondos"
        load={loaders.backgrounds}
        getKey={itemKey}
        renderCard={(o) => <WorkCard {...o} folder="so" />}
        emptyMessage="Todavía no publicó fondos."
      />
      <CardSection
        title="Objetos"
        load={loaders.objects}
        getKey={itemKey}
        renderCard={(o) => <WorkCard {...o} folder="so" />}
        emptyMessage="Todavía no publicó objetos."
      />
    </>
  )
}
