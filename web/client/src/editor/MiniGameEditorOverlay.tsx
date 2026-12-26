import { useCallback, useEffect, useRef, useState } from 'react'
import { UnityAppOverlay } from '../common/UnityAppOverlay'
import { invalidateImages } from '../data/images'
import { invalidateStories } from '../data/stories'
import { invalidateWorks } from '../data/works'
import { LeaveDialog } from './LeaveDialog'
import { MiniGameEditorPanel, type SaveState, type TabId } from './MiniGameEditorPanel'
import type { MiniGameInfoValues, ThumbState } from './MiniGameInfo'
import type { StoryCommand } from './storyEditor'
import { STORY_CROP, useStoryEditor } from './useStoryEditor'
import {
  MINIGAME_EDITOR_PROTOCOL,
  type MiniGameCommand,
  type MiniGameDescription,
  type MiniGameSaved,
  type MiniGameThumb,
  type MiniGameValues,
  type MiniGameView,
  type MiniGameWorkRefreshed,
} from './minigameEditor'

interface Props {
  // The editor build, opening the minigame
  url: string
  texts: { missing: string; error: string; signedOut: string }
  onClose: () => void
}

const noValues: MiniGameValues = { values: {}, works: {}, parallax: null, changed: false }

// The minigame editor: the preview (Unity) next to the panel with everything that can be changed. The editors of its
// works (a character, a background...) are the ones of Unity: while one is open, Unity takes the whole window. A
// story is made or edited in the story editor of the page, as in the story editor itself
export function MiniGameEditorOverlay({ url, texts, onClose }: Props) {
  const frame = useRef<HTMLIFrameElement>(null)
  const [description, setDescription] = useState<MiniGameDescription | null>(null)
  const [current, setCurrent] = useState<MiniGameValues>(noValues)
  // The editor of a work is open
  const [isFull, setIsFull] = useState(false)
  // Kept here: the panel is not there while the editor of a work is open
  const [tab, setTab] = useState<TabId | null>(null)
  // Changes when a work was saved there: the ones shown are read again
  const [worksVersion, setWorksVersion] = useState(0)
  // The name and privacy as they are in the page. null: nothing was changed, the ones of the description
  const [editedInfo, setEditedInfo] = useState<MiniGameInfoValues | null>(null)
  const [newThumb, setNewThumb] = useState<string | null>(null)
  const [thumbState, setThumbState] = useState<ThumbState>('idle')
  const [saveState, setSaveState] = useState<SaveState>('idle')
  // The answer of the last refresh of a work, shown for a while. null: none
  const [refreshNotice, setRefreshNotice] = useState<string | null>(null)
  useEffect(() => {
    if (!refreshNotice) return
    const timer = window.setTimeout(() => setRefreshNotice(null), 5000)
    return () => window.clearTimeout(timer)
  }, [refreshNotice])
  // Asking whether to close it without saving
  const [isLeaving, setIsLeaving] = useState(false)
  // Asking whether to go back to the minigame without saving the story
  const [isLeavingStory, setIsLeavingStory] = useState(false)

  const post = useCallback(
    (command: unknown) => {
      const origin = new URL(url, window.location.href).origin
      frame.current?.contentWindow?.postMessage({ source: 'fabulab-web', action: 'editor', command }, origin)
    },
    [url],
  )
  // Unity passes them to the story editor
  const postStory = useCallback((command: StoryCommand) => post({ ...command, story: true }), [post])
  const story = useStoryEditor(postStory)
  const { handleMessage: handleStoryMessage, reset: resetStory } = story
  // A story of the minigame is open (else the editor of another work, or none)
  const isStory = isFull && !!story.state

  useEffect(() => {
    setDescription(null)
    setCurrent(noValues)
    setIsFull(false)
    setTab(null)
    setEditedInfo(null)
    setNewThumb(null)
    setThumbState('idle')
    setSaveState('idle')
    setIsLeaving(false)
    setIsLeavingStory(false)
    resetStory()
  }, [url, resetStory])

  const savedInfo: MiniGameInfoValues = { name: description?.name ?? '', isPublic: description?.isPublic ?? false }
  const info = editedInfo ?? savedInfo
  const changed = current.changed || info.name !== savedInfo.name || info.isPublic !== savedInfo.isPublic
  const saving = saveState === 'saving'
  const mustAsk = changed || saving || story.changed || story.saving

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

  // The story: back to the minigame
  const { send: sendStory } = story
  const closeStory = useCallback(() => {
    if (story.saving) return // it goes back once saved
    if (story.changed) setIsLeavingStory(true)
    else sendStory({ type: 'leave' })
  }, [story.saving, story.changed, sendStory])
  const stayInStory = useCallback(() => setIsLeavingStory(false), [])
  const leaveStory = useCallback(() => {
    setIsLeavingStory(false)
    sendStory({ type: 'leave' })
  }, [sendStory])

  // To use the keyboard in it without a click first
  useEffect(() => {
    if (isFull) frame.current?.focus()
  }, [isFull])

  const onMessage = useCallback(
    (event: string, payload: unknown) => {
      if (handleStoryMessage(event, payload)) return
      if (event === 'minigameDescription') {
        const described = payload as MiniGameDescription
        setDescription(described)
        if (described.protocol === MINIGAME_EDITOR_PROTOCOL) setCurrent(valuesOf(described))
      } else if (event === 'minigameValues') {
        setCurrent(payload as MiniGameValues)
      } else if (event === 'minigameView') {
        setIsFull((payload as MiniGameView).full)
        // A story opens with its first state, and is not open any more once back
        resetStory()
        setIsLeavingStory(false)
      } else if (event === 'minigameWorkSaved') {
        invalidateWorks()
        invalidateStories()
        invalidateImages()
        setWorksVersion((v) => v + 1)
      } else if (event === 'minigameWorkRefreshed') {
        const { changed } = payload as MiniGameWorkRefreshed
        setRefreshNotice(
          changed ? 'Actualizado con sus últimos cambios. Guardá el juego para que quede así.' : 'Ya estaba actualizado.',
        )
      } else if (event === 'minigameThumb') {
        const { image } = payload as MiniGameThumb
        setThumbState(image ? 'idle' : 'failed')
        if (!image) return
        setNewThumb(image)
        setCurrent((before) => ({ ...before, changed: true }))
      } else if (event === 'minigameSaved') {
        const { ok } = payload as MiniGameSaved
        setSaveState(ok ? 'saved' : 'failed')
        // The description that came before has the name as it was saved
        if (ok) setEditedInfo(null)
      }
    },
    [handleStoryMessage, resetStory],
  )

  const send = useCallback(
    (command: MiniGameCommand) => {
      // Shown at once; Unity answers with what it kept (minigameValues)
      setCurrent((before) => applied(before, command))
      if (command.type === 'save') setSaveState('saving')
      // "Guardado" goes away with the next change
      else setSaveState((before) => (before === 'saved' ? 'idle' : before))
      if (command.type === 'takeThumbnail' || command.type === 'useSplashThumbnail') setThumbState('taking')
      post(command)
    },
    [post],
  )

  return (
    <>
      <UnityAppOverlay
        url={url}
        source="fabulab-editor"
        label="Editor"
        texts={texts}
        onClose={isStory ? closeStory : close}
        onMessage={onMessage}
        frameRef={frame}
        layout={isStory ? (story.isFull ? 'full' : 'split-wide') : description && !isFull ? 'split' : 'full'}
        below={isStory && story.below}
        frameCrop={STORY_CROP}
        info={
          isStory
            ? story.panel
            : description &&
              (description.protocol === MINIGAME_EDITOR_PROTOCOL ? (
                <MiniGameEditorPanel
                  description={description}
                  current={current}
                  send={send}
                  chosenTab={tab}
                  onTabChange={setTab}
                  worksVersion={worksVersion}
                  info={info}
                  onInfoChange={setEditedInfo}
                  newThumb={newThumb}
                  thumbState={thumbState}
                  changed={changed}
                  saveState={saveState}
                  refreshNotice={refreshNotice}
                />
              ) : (
                <p className="minigame-editor-notice">
                  Hay una versión nueva del editor. Recargá la página para usarla.
                </p>
              ))
        }
      />
      {isLeaving && <LeaveDialog onStay={stay} onLeave={onClose} />}
      {isLeavingStory && (
        <LeaveDialog onStay={stayInStory} onLeave={leaveStory} text="Vas a perder los cambios de la historia." />
      )}
    </>
  )
}

function valuesOf(d: MiniGameDescription): MiniGameValues {
  const parts = [...d.parts, ...d.backgrounds, ...d.stories]
  return {
    values: Object.fromEntries(d.settings.map((s) => [s.id, s.value])),
    works: Object.fromEntries(parts.map((p) => [p.id, p.work])),
    parallax: d.parallax,
    changed: d.changed,
  }
}

// What is expected after a command, until Unity answers
function applied(before: MiniGameValues, command: MiniGameCommand): MiniGameValues {
  switch (command.type) {
    case 'set':
      return { ...before, changed: true, values: { ...before.values, [command.id]: command.value } }
    case 'setPart': {
      const work = command.work ? { kind: command.kind, id: command.work } : null
      return { ...before, changed: true, works: { ...before.works, [command.id]: work } }
    }
    case 'addParallax':
      return { ...before, changed: true, parallax: [...(before.parallax ?? []), command.work] }
    case 'removeParallax':
      return { ...before, changed: true, parallax: before.parallax?.filter((_, i) => i !== command.index) ?? null }
    default:
      return before
  }
}
