import { useCallback, useEffect, useRef, useState } from 'react'
import { UnityAppOverlay } from '../common/UnityAppOverlay'
import { invalidateImages } from '../data/images'
import { invalidateStories } from '../data/stories'
import { invalidateWorks } from '../data/works'
import { LeaveDialog } from './LeaveDialog'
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
const STORY_CROP = { top: 60 / 537.48, bottom: 177.48 / 537.48 }

interface Props {
  // The editor build, opening the story
  url: string
  texts: { missing: string; error: string; signedOut: string }
  onClose: () => void
}

// The story editor: the story (Unity) with its timeline under it, next to the panel with the works to add, the name and saving.
// The editors of its works (a new character, the background...) are the ones of Unity: while one is open, Unity
// takes the whole window
export function StoryEditorOverlay({ url, texts, onClose }: Props) {
  const frame = useRef<HTMLIFrameElement>(null)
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
  const [isLeaving, setIsLeaving] = useState(false)

  useEffect(() => {
    setState(null)
    setOptions(null)
    setIsFull(false)
    setTab(null)
    setEditedInfo(null)
    setSaveState('idle')
    setIsLeaving(false)
  }, [url])

  const savedInfo: StoryInfo = { name: state?.name ?? '', isPublic: state?.isPublic ?? false }
  const info = editedInfo ?? savedInfo
  const changed = !!state?.changed || info.name !== savedInfo.name || info.isPublic !== savedInfo.isPublic
  const saving = saveState === 'saving'
  const mustAsk = changed || saving

  // Closing or reloading the tab of the browser: it asks in its own words
  useEffect(() => {
    if (!mustAsk) return
    const ask = (e: BeforeUnloadEvent) => e.preventDefault()
    window.addEventListener('beforeunload', ask)
    return () => window.removeEventListener('beforeunload', ask)
  }, [mustAsk])

  const close = useCallback(() => {
    if (saving) return // it closes when it is done: half of it would be lost
    if (changed) setIsLeaving(true)
    else onClose()
  }, [saving, changed, onClose])
  const stay = useCallback(() => setIsLeaving(false), [])

  // To use the keyboard in it without a click first
  useEffect(() => {
    if (isFull) frame.current?.focus()
  }, [isFull])

  const onMessage = useCallback((event: string, payload: unknown) => {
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
    } else if (event === 'closed') {
      // Ex: deleted. The lists of the site show it as it is now
      invalidateStories()
    }
  }, [])

  const send = useCallback(
    (command: StoryCommand) => {
      if (command.type === 'save') setSaveState('saving')
      // "¡Guardado!" goes away with the next change
      else setSaveState((before) => (before === 'saved' ? 'idle' : before))
      const origin = new URL(url, window.location.href).origin
      frame.current?.contentWindow?.postMessage({ source: 'fabulab-web', action: 'editor', command }, origin)
    },
    [url],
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

  return (
    <>
      <UnityAppOverlay
        url={url}
        source="fabulab-editor"
        label="Editor de historias"
        texts={texts}
        onClose={close}
        onMessage={onMessage}
        frameRef={frame}
        layout={state && !isFull ? 'split-wide' : 'full'}
        // The timeline: under the story, whatever the panel shows
        below={state && compatible && <StoryFilmBar film={state.film} options={options} time={time} send={send} />}
        frameCrop={STORY_CROP}
        info={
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
        }
      />
      {isLeaving && <LeaveDialog onStay={stay} onLeave={onClose} text="Vas a perder los cambios de la historia." />}
    </>
  )
}
