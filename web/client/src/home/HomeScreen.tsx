import { asset } from '../common/asset'
import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { AuthScreen } from '../auth/AuthScreen'
import { signOut } from '../auth/authService'
import type { Session } from '../auth/useSession'
import { RemoteImage } from '../common/RemoteImage'
import { EditorOverlay, type EditorRequest, type EditorWorkType } from '../editor/EditorOverlay'
import { imageUrl, invalidateImages } from '../data/images'
import { invalidateStories, loadFeaturedStories, loadUserStories, type StoryMeta } from '../data/stories'
import { invalidateWorks, loadPublicWorks, loadUserWorks, ObjectType, type WorkMeta } from '../data/works'
import {
  invalidateMiniGames,
  loadPublicMiniGames,
  loadUserMiniGames,
  mechanicTags,
  type MiniGameMeta,
} from '../data/minigames'
import { useUrlParam } from '../common/useUrlParam'
import { MiniGamesOverlay } from '../minigames/MiniGamesOverlay'
import { WorkInfoPanel } from '../player/WorkInfoPanel'
import { StoryPlayerOverlay } from '../player/StoryPlayerOverlay'
import { useStoryUrl } from '../player/useStoryUrl'
import { ArtistsSection } from './ArtistsSection'
import { CardSection } from './CardSection'
import { CharacterViewInfo } from './CharacterViewInfo'
import { HomeActionsContext } from './HomeActions'
import { LikesProvider } from './LikesContext'
import type { ManagedKind } from '../data/workActions'
import { CreateCard, WorkCard } from './WorkCard'
import { WorkInfoDialog, type ManagedWork } from './WorkInfoDialog'
import { ProfilePhotoDialog } from './ProfilePhotoDialog'
import { SearchBar } from './SearchBar'
import { StoryGameCard } from './StoryGameCard'
import { UserPage } from './UserPage'
import { loadStoryGames, storyGameTag, type StoryGameMeta } from '../data/storyGames'
import { makeSearchFilter, useTags } from './search'

type Tab = 'home' | 'stories' | 'characters' | 'objects' | 'games' | 'artists'

const tabs: { id: Tab; label: string }[] = [
  { id: 'home', label: 'Home' },
  { id: 'games', label: 'Juegos' },
  { id: 'stories', label: 'Historias' },
  { id: 'characters', label: 'Personajes' },
  { id: 'objects', label: 'Arte' },
  { id: 'artists', label: 'Artistas' },
]

// The tags the search of each tab offers, the ones the artists put on their works (null: no search, or works without
// them). The games are filtered by their mechanic instead (gameTags)
const tabTags: Record<Tab, ManagedKind | null> = {
  home: null,
  stories: 'stories',
  characters: 'characters',
  objects: 'so',
  games: null,
  artists: null,
}

// The tags of the search of the games: the mechanic of each minigame, and the story games
const gameTags = [...mechanicTags, storyGameTag]

// Stable loaders: CardSection loads again when its loader changes
const loadCharacters = () => loadPublicWorks('characters')
const loadObjects = () => loadPublicWorks('so').then((all) => all.filter((o) => o.type === ObjectType.generic))
const loadBackgrounds = () =>
  loadPublicWorks('so').then((all) => all.filter((o) => o.type === ObjectType.background))
const itemKey = (item: StoryMeta | WorkMeta | MiniGameMeta | StoryGameMeta) => item.id

// Why a guest must sign in, by what it tried to do
const signInReasons: Record<EditorRequest['type'], string> = {
  story: 'Ingresá o registrate para crear tus historias',
  character: 'Ingresá o registrate para crear tus personajes',
  object: 'Ingresá o registrate para crear tus objetos',
  background: 'Ingresá o registrate para crear tus fondos',
  minigame: 'Ingresá o registrate para hacer tus juegos',
  storygame: 'Ingresá o registrate para jugar',
  profilephoto: 'Ingresá o registrate para tener tu foto',
  // Not asked: guests see the characters too
  characterview: '',
}

// The video shown beside the sign in panel, by what the guest tried to make (none: only the panel)
const signInVideosUrl = 'https://dev.yaguar.xyz/fabulab/videos/'
const signInVideos: Partial<Record<EditorRequest['type'], string>> = {
  story: signInVideosUrl + 'historias_1_low.mp4',
  character: signInVideosUrl + 'personajes_low.mp4',
  object: signInVideosUrl + 'Objetos.mp4',
  background: signInVideosUrl + 'Fondos.mp4',
  // TODO: minigame, once there is a video of how to make a game
}

// The popup of a work of the user: what it is, how the editor opens it and the work
interface ManagedRequest {
  kind: ManagedKind
  editorType: EditorWorkType
  kindName?: string
  work: ManagedWork
}

// The sign in panel: open, with what to do once signed in
interface SignInPrompt {
  reason?: string
  video?: string
  then?: EditorRequest
}

interface Props {
  session: Session
}

export function HomeScreen({ session }: Props) {
  const { user, isGuest, profile, setProfile } = session
  // Guests have no works of their own: their "Mis ..." sections are empty
  const uid = isGuest || !user ? null : user.uid
  const [tab, setTab] = useState<Tab>('home')
  const { storyId: openStoryId, openStory, closeStory: closePlayer } = useStoryUrl()
  const [editorRequest, setEditorRequest] = useState<EditorRequest | null>(null)
  const [signInPrompt, setSignInPrompt] = useState<SignInPrompt | null>(null)
  const [managed, setManaged] = useState<ManagedRequest | null>(null)
  // "Mi foto": choosing the character whose face is the profile photo
  const [choosingPhoto, setChoosingPhoto] = useState(false)
  // The game being played lives in the URL (?minigame=<id>), so it can be shared by copying the link
  const { value: miniGameId, open: openMiniGame, close: closeMiniGames } = useUrlParam('minigame')
  // The page of a user (?user=<uid>), shown instead of the tabs: it can be shared by copying the link
  const { value: userPageId, open: openUser, close: closeUserPage } = useUrlParam('user')
  // Changes when the editor closes or the user changes: the sections load again
  const [dataVersion, setDataVersion] = useState(0)
  const name = profile?.username || user?.email || ''
  // The search of the tab (all but the home): it filters all its sections by name and tags
  const [searchText, setSearchText] = useState('')
  const [searchTags, setSearchTags] = useState<string[]>([])
  const workTags = useTags(tabTags[tab])
  const isGames = tab === 'games'
  const tags = isGames ? gameTags : workTags
  // A game has a single mechanic: choosing several shows the games of any of them
  const filter = useMemo(
    () => makeSearchFilter(searchText, searchTags, tags, isGames),
    [searchText, searchTags, tags, isGames],
  )

  // Another tab: a new search
  useEffect(() => {
    setSearchText('')
    setSearchTags([])
  }, [tab])

  // Creating or editing needs an account: guests are asked to sign in first (only looking at a character does not)
  const openEditor = useCallback(
    (request: EditorRequest) => {
      if (isGuest && request.type !== 'characterview')
        setSignInPrompt({ reason: signInReasons[request.type], video: signInVideos[request.type], then: request })
      else setEditorRequest(request)
    },
    [isGuest],
  )

  // The minigames are played by guests too (as the anonymous user of the session): only their scores are not saved

  // Once signed in, the panel closes and what the guest tried to do goes on
  useEffect(() => {
    if (isGuest || !signInPrompt) return
    setSignInPrompt(null)
    if (signInPrompt.then) setEditorRequest(signInPrompt.then)
  }, [isGuest, signInPrompt])

  const closeSignIn = useCallback(() => setSignInPrompt(null), [])

  // Another user (signed in or out): their own works must load again
  useEffect(() => {
    setDataVersion((v) => v + 1)
  }, [uid])

  // The works may have changed: the sections load again
  const reloadData = useCallback(() => {
    invalidateStories()
    invalidateWorks()
    invalidateMiniGames()
    invalidateImages()
    setDataVersion((v) => v + 1)
  }, [])

  const homeActions = useMemo(() => ({ uid, openEditor, openUser }), [uid, openEditor, openUser])

  // A guest that tries to like something
  const askSignInToLike = useCallback(() => setSignInPrompt({ reason: 'Ingresá o registrate para dar me gusta' }), [])

  const closeEditor = useCallback(() => {
    // Only looking at a character changes nothing: no need to load again (the page stays where it was)
    const onlyViewed = editorRequest?.type === 'characterview'
    setEditorRequest(null)
    if (!onlyViewed) reloadData()
  }, [reloadData, editorRequest])

  // A work of the user: its popup, to change its info, edit, duplicate or delete it
  const manageWork = (kind: ManagedKind, editorType: EditorWorkType, work: ManagedWork, kindName?: string) =>
    setManaged({ kind, editorType, kindName, work })

  const userLoaders = useMemo(() => {
    if (!uid) {
      const none = () => Promise.resolve([])
      return { stories: none, characters: none, objects: none, backgrounds: none, minigames: none }
    }
    return {
      stories: () => loadUserStories(uid),
      minigames: () => loadUserMiniGames(uid),
      characters: () => loadUserWorks('characters', uid),
      objects: () => loadUserWorks('so', uid).then((all) => all.filter((o) => o.type === ObjectType.generic)),
      backgrounds: () => loadUserWorks('so', uid).then((all) => all.filter((o) => o.type === ObjectType.background)),
    }
  }, [uid])

  const renderPublicMiniGame = (game: MiniGameMeta, showPrivacy?: boolean) => (
    <WorkCard
      {...game}
      folder="minigames"
      action="play"
      showPrivacy={showPrivacy}
      onOpen={() => openMiniGame(game.id)}
      // Saving a minigame of another user makes a copy in the account of the user
      secondaryLabel={game.userID === uid ? 'Editar' : 'Hacer mi versión'}
      onSecondary={() => openEditor({ type: 'minigame', id: game.id })}
    />
  )

  // A story game (ex: "¿Cómo termina?") is played in the editor: the user finishes its stories
  const renderStoryGame = (game: StoryGameMeta) => (
    <StoryGameCard game={game} onPlay={() => openEditor({ type: 'storygame', id: game.id })} />
  )

  const playStory = (story: StoryMeta, showPrivacy?: boolean) => (
    <WorkCard {...story} folder="stories" action="play" showPrivacy={showPrivacy} onOpen={() => openStory(story.id)} />
  )

  return (
    <HomeActionsContext.Provider value={homeActions}>
    <LikesProvider uid={uid} onSignInNeeded={askSignInToLike} dataVersion={dataVersion}>
    <div className="app">
      <header className="app-header">
        {/* Back to the home tab, from any tab or page of an artist */}
        <button
          type="button"
          className="header-logo-button"
          onClick={() => {
            if (userPageId) closeUserPage()
            setTab('home')
            window.scrollTo(0, 0)
          }}
          aria-label="Fabulab: ir al inicio"
        >
          <img className="header-logo" src={asset('images/logo-orange.png')} alt="" />
        </button>

        <nav className="tabs" aria-label="Secciones">
          {tabs.map((t) => (
            <button
              key={t.id}
              type="button"
              className={`tab ${!userPageId && tab === t.id ? 'is-active' : ''}`}
              aria-current={!userPageId && tab === t.id ? 'page' : undefined}
              onClick={() => {
                if (userPageId) closeUserPage()
                setTab(t.id)
              }}
            >
              {t.label}
            </button>
          ))}
        </nav>

        {uid ? (
          // Shown again after the editor (ex: a new profile photo)
          <UserMenu key={dataVersion} uid={uid} name={name} onOpenPage={() => openUser(uid)} onOpenPhoto={() => setChoosingPhoto(true)} />
        ) : (
          <button type="button" className="button button-primary header-login" onClick={() => setSignInPrompt({})}>
            Ingresar
          </button>
        )}
      </header>

      <main className="app-content" key={dataVersion}>
        {userPageId ? (
          <UserPage uid={userPageId} renderMiniGame={renderPublicMiniGame} renderStory={playStory} />
        ) : (
        <>
        {/* Artists: their section has its own search */}
        {tab !== 'home' && tab !== 'artists' && (
          <SearchBar
            text={searchText}
            onTextChange={setSearchText}
            tags={tags}
            chosenTags={searchTags}
            onChosenTagsChange={setSearchTags}
          />
        )}

        {tab === 'home' && (
          <>
            <CardSection
              title="Juegos destacados"
              load={loadPublicMiniGames}
              getKey={itemKey}
              renderCard={renderPublicMiniGame}
              emptyMessage="Todavía no hay juegos publicados."
            />
            <CardSection
              title="Juegos de historias"
              load={loadStoryGames}
              getKey={itemKey}
              renderCard={renderStoryGame}
              emptyMessage="Todavía no hay juegos de historias."
            />
            <CardSection
              title="Historias destacadas"
              load={loadFeaturedStories}
              getKey={itemKey}
              renderCard={playStory}
              emptyMessage="Todavía no hay historias publicadas."
            />
          </>
        )}

        {tab === 'artists' && <ArtistsSection />}

        {tab === 'stories' && (
          <>
            <CardSection
              filter={filter}
              title="Mis historias"
              own
              load={userLoaders.stories}
              getKey={itemKey}
              firstCard={<CreateCard label="Crear historia" onCreate={() => openEditor({ type: 'story' })} />}
              renderCard={(story) => (
                <WorkCard
                  {...story}
                  folder="stories"
                  action="edit"
                  showPrivacy
                  onOpen={() => manageWork('stories', 'story', story)}
                />
              )}
              emptyMessage=""
            />
            <CardSection
              filter={filter}
              title="Historias"
              load={loadFeaturedStories}
              getKey={itemKey}
              renderCard={playStory}
              emptyMessage="Todavía no hay historias publicadas."
            />
          </>
        )}

        {tab === 'characters' && (
          <>
            <CardSection
              filter={filter}
              title="Mis personajes"
              own
              load={userLoaders.characters}
              getKey={itemKey}
              firstCard={
                <CreateCard label="Crear personaje" onCreate={() => openEditor({ type: 'character' })} />
              }
              renderCard={(c) => (
                <WorkCard
                  {...c}
                  folder="characters"
                  action="edit"
                  showPrivacy
                  onOpen={() => manageWork('characters', 'character', c)}
                />
              )}
              emptyMessage=""
            />
            <CardSection
              filter={filter}
              title="Personajes"
              load={loadCharacters}
              getKey={itemKey}
              renderCard={(c) => <WorkCard {...c} folder="characters" />}
              emptyMessage="Todavía no hay personajes publicados."
            />
          </>
        )}

        {tab === 'objects' && (
          <>
            <CardSection
              filter={filter}
              title="Mis objetos"
              own
              load={userLoaders.objects}
              getKey={itemKey}
              firstCard={<CreateCard label="Crear objeto" onCreate={() => openEditor({ type: 'object' })} />}
              renderCard={(o) => (
                <WorkCard
                  {...o}
                  folder="so"
                  action="edit"
                  showPrivacy
                  onOpen={() => manageWork('so', 'object', o)}
                />
              )}
              emptyMessage=""
            />
            <CardSection
              filter={filter}
              title="Mis fondos"
              own
              load={userLoaders.backgrounds}
              getKey={itemKey}
              firstCard={
                <CreateCard label="Crear fondo" onCreate={() => openEditor({ type: 'background' })} />
              }
              renderCard={(o) => (
                <WorkCard
                  {...o}
                  folder="so"
                  action="edit"
                  showPrivacy
                  onOpen={() => manageWork('so', 'background', o, 'fondo')}
                />
              )}
              emptyMessage=""
            />
            <CardSection
              filter={filter}
              title="Objetos"
              load={loadObjects}
              getKey={itemKey}
              renderCard={(o) => <WorkCard {...o} folder="so" />}
              emptyMessage="Todavía no hay objetos publicados."
            />
            <CardSection
              filter={filter}
              title="Fondos"
              load={loadBackgrounds}
              getKey={itemKey}
              renderCard={(o) => <WorkCard {...o} folder="so" />}
              emptyMessage="Todavía no hay fondos publicados."
            />
          </>
        )}

        {tab === 'games' && (
          <>
            <CardSection
              filter={filter}
              title="Mis juegos"
              own
              load={userLoaders.minigames}
              getKey={itemKey}
              renderCard={(game) => (
                <WorkCard
                  {...game}
                  folder="minigames"
                  action="play"
                  showPrivacy
                  onOpen={() => openMiniGame(game.id)}
                  secondaryLabel="Editar"
                  onSecondary={() => openEditor({ type: 'minigame', id: game.id })}
                />
              )}
              emptyMessage="Todavía no hiciste juegos. Elegí uno de abajo y hacé tu versión."
            />
            <CardSection
              filter={filter}
              title="Juegos"
              load={loadPublicMiniGames}
              getKey={itemKey}
              renderCard={renderPublicMiniGame}
              emptyMessage="Todavía no hay juegos publicados."
            />
            <CardSection
              filter={filter}
              title="Juegos de historias"
              load={loadStoryGames}
              getKey={itemKey}
              renderCard={renderStoryGame}
              emptyMessage="Todavía no hay juegos de historias."
            />
          </>
        )}
        </>
        )}
      </main>

      {managed && (
        <WorkInfoDialog
          kind={managed.kind}
          kindName={managed.kindName}
          work={managed.work}
          onEdit={() => {
            setManaged(null)
            openEditor({ type: managed.editorType, id: managed.work.id })
          }}
          onDuplicated={(copy) => setManaged({ ...managed, work: copy })}
          onChanged={reloadData}
          onClose={() => setManaged(null)}
        />
      )}

      {/* The editor makes the photo from the face of the character on its own, hidden, and closes */}
      {choosingPhoto && uid && (
        <ProfilePhotoDialog
          uid={uid}
          onChoose={(id) => {
            setChoosingPhoto(false)
            openEditor({ type: 'profilephoto', id })
          }}
          onCreate={() => {
            setChoosingPhoto(false)
            openEditor({ type: 'character' })
          }}
          onClose={() => setChoosingPhoto(false)}
        />
      )}

      <StoryPlayerOverlay
        storyId={openStoryId}
        onClose={closePlayer}
        info={openStoryId && <WorkInfoPanel kind="story" workId={openStoryId} onCloseForEditor={closePlayer} />}
      />
      <EditorOverlay
        request={editorRequest}
        onClose={closeEditor}
        info={
          editorRequest?.type === 'characterview' &&
          editorRequest.id && (
            <CharacterViewInfo
              characterId={editorRequest.id}
              onMakeVersion={() => {
                const id = editorRequest.id
                setEditorRequest(null)
                openEditor({ type: 'character', id })
              }}
              onOpenArtist={(artist) => {
                setEditorRequest(null)
                openUser(artist)
              }}
              onOpenStory={(id) => {
                setEditorRequest(null)
                openStory(id)
              }}
              onOpenMiniGame={(id) => {
                setEditorRequest(null)
                openMiniGame(id)
              }}
            />
          )
        }
      />
      <MiniGamesOverlay gameId={miniGameId} onClose={closeMiniGames} onPlay={openMiniGame} />

      {signInPrompt && (
        <AuthScreen
          reason={signInPrompt.reason}
          video={signInPrompt.video}
          onSignedUp={setProfile}
          onClose={closeSignIn}
        />
      )}
    </div>
    </LikesProvider>
    </HomeActionsContext.Provider>
  )
}

interface UserMenuProps {
  uid: string
  name: string
  onOpenPage: () => void
  onOpenPhoto: () => void
}

function UserMenu({ uid, name, onOpenPage, onOpenPhoto }: UserMenuProps) {
  const [open, setOpen] = useState(false)
  const menu = useRef<HTMLDivElement>(null)
  const loadPicture = useCallback(() => imageUrl(uid, 'profile', uid), [uid])

  useEffect(() => {
    if (!open) return
    function close(e: MouseEvent) {
      if (menu.current && !menu.current.contains(e.target as Node)) setOpen(false)
    }
    function closeOnEscape(e: KeyboardEvent) {
      if (e.key === 'Escape') setOpen(false)
    }
    document.addEventListener('mousedown', close)
    document.addEventListener('keydown', closeOnEscape)
    return () => {
      document.removeEventListener('mousedown', close)
      document.removeEventListener('keydown', closeOnEscape)
    }
  }, [open])

  return (
    <div className="user-menu" ref={menu}>
      <button
        type="button"
        className="user-button"
        aria-haspopup="menu"
        aria-expanded={open}
        onClick={() => setOpen((v) => !v)}
      >
        <span className="user-name">{name}</span>
        <span className="avatar">
          <span className="avatar-initial" aria-hidden="true">{name.charAt(0).toUpperCase()}</span>
          <RemoteImage load={loadPicture} alt="" />
        </span>
      </button>
      {open && (
        <div className="user-dropdown" role="menu">
          <button
            type="button"
            role="menuitem"
            onClick={() => {
              setOpen(false)
              onOpenPage()
            }}
          >
            Mi página
          </button>
          <button
            type="button"
            role="menuitem"
            onClick={() => {
              setOpen(false)
              onOpenPhoto()
            }}
          >
            Mi foto
          </button>
          <button type="button" role="menuitem" onClick={() => signOut()}>
            Cerrar sesión
          </button>
        </div>
      )}
    </div>
  )
}
