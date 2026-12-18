import { useCallback, useEffect, useMemo, useState } from 'react'
import { RemoteImage } from '../common/RemoteImage'
import { imageUrl } from '../data/images'
import { loadAllStories, loadUserStories } from '../data/stories'
import { loadTags } from '../data/workActions'
import { loadPublicWorks, loadUserWorks, ObjectType } from '../data/works'
import { auth } from '../firebase'
import { SearchBar } from '../home/SearchBar'
import { makeSearchFilter, useTags } from '../home/search'
import { folderOf, type MiniGamePart, type PartWork, type PartWorkKind } from './minigameEditor'

const createLabels: Record<PartWorkKind, string> = {
  character: 'Crear personaje',
  object: 'Crear objeto',
  background: 'Crear fondo',
  story: 'Crear historia',
}

// A work that can be picked
interface Option {
  id: string
  name: string
  userID: string
  isPublic: boolean
  tags: string[]
}

// Works added each time "Ver más" is pressed
const PAGE_SIZE = 40

interface Props {
  // figure: a character or an object, one list at a time
  kind: MiniGamePart['kind']
  // The one it has now, shown chosen
  selected?: PartWork | null
  onPick: (work: PartWork) => void
  // Makes a new one. Without it there is no "Crear"
  onCreate?: (kind: PartWorkKind) => void
  // Shown greyed out, but they can still be picked (ex: the characters already in the story)
  used?: ReadonlySet<string>
  // Changes when a work may have been saved: the list is read again
  version?: number
}

// The works that can be picked: the ones of the artist first (also the private ones), then the public ones of the
// others. With a search by name and tags
export function WorkGrid({ kind, selected = null, onPick, onCreate, used, version = 0 }: Props) {
  const [figureKind, setFigureKind] = useState<'character' | 'object'>(
    selected?.kind === 'object' ? 'object' : 'character',
  )
  const workKind: PartWorkKind = kind === 'figure' ? figureKind : kind
  const folder = folderOf(workKind)

  const [loaded, setLoaded] = useState<{ kind: PartWorkKind; works: Option[] } | null>(null)
  const [error, setError] = useState(false)
  const [text, setText] = useState('')
  const [chosenTags, setChosenTags] = useState<string[]>([])
  const [visible, setVisible] = useState(PAGE_SIZE)
  const tags = useTags(folder)

  useEffect(() => {
    let current = true
    setError(false)
    loadOptions(workKind)
      .then((works) => current && setLoaded({ kind: workKind, works }))
      .catch((e) => {
        console.error('Could not load the works to pick', e)
        if (current) setError(true)
      })
    return () => {
      current = false
    }
  }, [workKind, version])

  // Another list, or another search: from its first works
  useEffect(() => setVisible(PAGE_SIZE), [workKind, text, chosenTags])

  const works = loaded?.kind === workKind ? loaded.works : null
  const shown = useMemo(() => {
    const filter = makeSearchFilter(text, chosenTags, tags)
    return works && filter ? works.filter(filter) : works
  }, [works, text, chosenTags, tags])

  const changeFigureKind = (next: 'character' | 'object') => {
    setFigureKind(next)
    setChosenTags([]) // the characters and the objects have their own tags
  }

  return (
    <>
      {kind === 'figure' && (
        <div className="minigame-tabs" role="group" aria-label="Qué querés elegir">
          {(['character', 'object'] as const).map((k) => (
            <button
              key={k}
              type="button"
              className={`chip ${figureKind === k ? 'is-on' : ''}`}
              aria-pressed={figureKind === k}
              onClick={() => changeFigureKind(k)}
            >
              {k === 'character' ? 'Personajes' : 'Objetos'}
            </button>
          ))}
        </div>
      )}

      <SearchBar
        text={text}
        onTextChange={setText}
        tags={tags}
        chosenTags={chosenTags}
        onChosenTagsChange={setChosenTags}
      />

      {error && <p className="section-message">No pudimos cargar la lista. Probá de nuevo en un rato.</p>}
      {shown && shown.length === 0 && (
        <p className="section-message">
          {works?.length ? 'Nada coincide con la búsqueda.' : 'Todavía no hay nada para elegir.'}
        </p>
      )}

      {!error && (
        <ul className="photo-grid" aria-busy={shown === null}>
          {onCreate && (
            <li>
              <button type="button" className="photo-option photo-create" onClick={() => onCreate(workKind)}>
                <span className="photo-thumb">
                  <svg viewBox="0 0 24 24" width="44" height="44" aria-hidden="true">
                    <path d="M12 5v14M5 12h14" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" />
                  </svg>
                </span>
                <span className="photo-name">{createLabels[workKind]}</span>
              </button>
            </li>
          )}
          {shown === null
            ? Array.from({ length: 8 }, (_, i) => (
                <li key={i}>
                  <span className="photo-option is-placeholder">
                    <span className="photo-thumb" />
                  </span>
                </li>
              ))
            : shown
                .slice(0, visible)
                .map((w) => (
                  <WorkOption
                    key={w.id}
                    work={w}
                    folder={folder}
                    version={version}
                    isSelected={selected?.id === w.id}
                    isUsed={used?.has(w.id) ?? false}
                    onChoose={() => onPick({ kind: workKind, id: w.id })}
                  />
                ))}
          {shown && visible < shown.length && (
            <li className="work-picker-more">
              <button type="button" className="button button-nav" onClick={() => setVisible((v) => v + PAGE_SIZE)}>
                Ver más
              </button>
            </li>
          )}
        </ul>
      )}
    </>
  )
}

interface OptionProps {
  work: Option
  folder: ReturnType<typeof folderOf>
  version: number
  isSelected: boolean
  isUsed: boolean
  onChoose: () => void
}

function WorkOption({ work, folder, version, isSelected, isUsed, onChoose }: OptionProps) {
  const loadThumb = useCallback(() => imageUrl(work.userID, folder, work.id), [work.userID, folder, work.id])
  return (
    <li>
      <button
        type="button"
        className={`photo-option ${isSelected ? 'is-selected' : ''} ${isUsed ? 'is-used' : ''}`}
        aria-current={isSelected || undefined}
        onClick={onChoose}
      >
        <span className="photo-thumb">
          {/* A work saved again has a new picture */}
          <RemoteImage key={version} load={loadThumb} alt="" />
          {!work.isPublic && <span className="work-private">Privado</span>}
          {isUsed && <span className="work-used">En la historia</span>}
        </span>
        <span className="photo-name">{work.name.trim() || 'Sin nombre'}</span>
      </button>
    </li>
  )
}

// The same works, in the same order, as the lists of Unity (MiniGameEditorOptions, ItemSelectionScreen)
async function loadOptions(kind: PartWorkKind): Promise<Option[]> {
  const uid = auth.currentUser?.uid
  if (kind === 'story') return loadStoryOptions(uid)
  const folder = kind === 'character' ? 'characters' : 'so'
  // Without an artist there are no own works: some old works have no userID, and they may be private
  const [own, all] = await Promise.all([uid ? loadUserWorks(folder, uid) : [], loadPublicWorks(folder)])
  const works = [...own, ...all.filter((w) => w.userID !== uid)]
  if (kind === 'character') return works
  const type = kind === 'background' ? ObjectType.background : ObjectType.generic
  return works.filter((w) => w.type === type)
}

// Only the stories made for minigames: the ones with the tag "minigame" (MiniGameCreation)
async function loadStoryOptions(uid: string | undefined): Promise<Option[]> {
  const [own, all, tags] = await Promise.all([uid ? loadUserStories(uid) : [], loadAllStories(), loadTags()])
  const tag = tags.find((t) => t.name.trim().toLowerCase() === 'minigame')
  if (!tag) return []
  const others = all.filter((s) => s.isPublic && s.userID !== uid).sort((a, b) => b.likes - a.likes)
  return [...own, ...others].filter((s) => s.tags.includes(tag.id))
}
