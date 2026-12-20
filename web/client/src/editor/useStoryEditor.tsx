import { useCallback, useEffect, useState, type ReactNode } from 'react'
import { invalidateImages } from '../data/images'
import { invalidateStories } from '../data/stories'
import { invalidateWorks } from '../data/works'
import type { SaveState } from './MiniGameEditorPanel'
import { StoryEditorPanel, type StoryInfo } from './StoryEditorPanel'
import { StoryFilmBar } from './StoryFilmBar'
import {
  STORY_EDITOR_PROTOCOL,
  type StoryCommand,
  type StoryOptions,
  type StorySaved,
  type StoryState,
  type StoryTab,
  type StoryTime,
  type StoryView,
} from './storyEditor'

// The story in Unity: its canvas is always 537.48 units tall (it scales with the height), with the story under a
// header of 60 and over the 177.48 of the old tools. Only the story is shown
export const STORY_CROP = { top: 60 / 537.48, bottom: 177.48 / 537.48 }

export interface StoryEditor {
  // null: no story is open (or not told yet)
  state: StoryState | null
  // The editor of one of its works (a new character, the background...) is open: Unity takes the whole page
  isFull: boolean
  // There is something not saved
  changed: boolean
  saving: boolean
  // The panel next to the story and the timeline under it. null: no story
  panel: ReactNode
  below: ReactNode
  // Handles the messages of the story editor (storyState...). False: it is not one of them
  handleMessage: (event: string, payload: unknown) => boolean
  send: (command: StoryCommand) => void
  // The story is not open any more
  reset: () => void
}

// The story editor of the page (StoryWebEditor in Unity): the story editor itself (?type=story) and a story made or
// edited from the minigame editor. post: sends a command to Unity
export function useStoryEditor(post: (command: StoryCommand) => void): StoryEditor {
  const [state, setState] = useState<StoryState | null>(null)
  const [options, setOptions] = useState<StoryOptions | null>(null)
  // While playing: the seconds played
  const [time, setTime] = useState<number | null>(null)
  const [isFull, setIsFull] = useState(false)
  // Kept here: the panel is not there while the editor of a work is open
  const [tab, setTab] = useState<StoryTab | null>(null)
  // Changes when a work may have been saved there: the lists are read again
  const [worksVersion, setWorksVersion] = useState(0)
  // The name and privacy as they are in the page. null: nothing was changed, the ones of Unity
  const [editedInfo, setEditedInfo] = useState<StoryInfo | null>(null)
  const [saveState, setSaveState] = useState<SaveState>('idle')

  const reset = useCallback(() => {
    setState(null)
    setTime(null)
    setIsFull(false)
    setTab(null)
    setEditedInfo(null)
    setSaveState('idle')
  }, [])

  const savedInfo: StoryInfo = { name: state?.name ?? '', isPublic: state?.isPublic ?? false }
  const info = editedInfo ?? savedInfo
  const changed = !!state?.changed || info.name !== savedInfo.name || info.isPublic !== savedInfo.isPublic
  const saving = saveState === 'saving'

  const handleMessage = useCallback((event: string, payload: unknown) => {
    if (event === 'storyState') {
      const next = payload as StoryState
      setState(next)
      if (!next.film?.playing) setTime(null)
    } else if (event === 'storyTime') {
      setTime((payload as StoryTime).time)
    } else if (event === 'storyOptions') {
      setOptions(payload as StoryOptions)
    } else if (event === 'storyView') {
      setIsFull((payload as StoryView).full)
    } else if (event === 'storyWorksChanged') {
      invalidateWorks()
      invalidateImages()
      setWorksVersion((v) => v + 1)
    } else if (event === 'storySaved') {
      const { ok } = payload as StorySaved
      setSaveState(ok ? 'saved' : 'failed')
      if (ok) {
        // The state that came before has the name as it was saved
        setEditedInfo(null)
        invalidateStories()
        invalidateImages()
      }
    } else {
      return false
    }
    return true
  }, [])

  const send = useCallback(
    (command: StoryCommand) => {
      if (command.type === 'save') setSaveState('saving')
      // "¡Guardado!" goes away with the next change
      else setSaveState((before) => (before === 'saved' ? 'idle' : before))
      post(command)
    },
    [post],
  )

  const chooseTab = useCallback(
    (next: StoryTab) => {
      setTab(next)
      send({ type: 'tab', tab: next })
    },
    [send],
  )

  // Replacing the selected one: its list is shown
  const replacing = state?.replacing ?? null
  useEffect(() => {
    if (replacing) setTab(replacing === 'character' ? 'characters' : 'objects')
  }, [replacing])

  const compatible = state?.protocol === STORY_EDITOR_PROTOCOL
  // A new story starts by choosing its background
  const shownTab: StoryTab = tab ?? (state && !state.hasBackground && !state.id ? 'backgrounds' : 'characters')

  const panel =
    state &&
    (compatible ? (
      <StoryEditorPanel
        state={state}
        options={options}
        send={send}
        tab={shownTab}
        onTabChange={chooseTab}
        worksVersion={worksVersion}
        info={info}
        onInfoChange={setEditedInfo}
        changed={changed}
        saveState={saveState}
      />
    ) : (
      <p className="minigame-editor-notice">Hay una versión nueva del editor. Recargá la página para usarla.</p>
    ))
  // Clicking a keyframe opens the tab "Escena": its duration, transition and light are what is edited there
  const below = state && compatible && (
    <StoryFilmBar
      film={state.film}
      options={options}
      time={time}
      send={send}
      onKeyframeClick={() => chooseTab('scene')}
    />
  )

  return { state, isFull, changed, saving, panel, below, handleMessage, send, reset }
}
