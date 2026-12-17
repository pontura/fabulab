import { useCallback, useEffect, useRef, useState } from 'react'
import { UnityAppOverlay } from '../common/UnityAppOverlay'
import { invalidateImages } from '../data/images'
import { invalidateStories } from '../data/stories'
import { invalidateWorks } from '../data/works'
import { LeaveDialog } from './LeaveDialog'
import { MiniGameEditorPanel, type SaveState, type TabId } from './MiniGameEditorPanel'
import type { MiniGameInfoValues, ThumbState } from './MiniGameInfo'
import {
  MINIGAME_EDITOR_PROTOCOL,
  type MiniGameCommand,
  type MiniGameDescription,
  type MiniGameSaved,
  type MiniGameThumb,
  type MiniGameValues,
  type MiniGameView,
} from './minigameEditor'

interface Props {
  // The editor build, opening the minigame
  url: string
  texts: { missing: string; error: string; signedOut: string }
  onClose: () => void
}

const noValues: MiniGameValues = { values: {}, works: {}, parallax: null, changed: false }

// The minigame editor: the preview (Unity) next to the panel with everything that can be changed. The editors of its
// works (a character, a story...) are the ones of Unity: while one is open, Unity takes the whole window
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
  // Asking whether to close it without saving
  const [isLeaving, setIsLeaving] = useState(false)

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
  }, [url])

  const savedInfo: MiniGameInfoValues = { name: description?.name ?? '', isPublic: description?.isPublic ?? false }
  const info = editedInfo ?? savedInfo
  const changed = current.changed || info.name !== savedInfo.name || info.isPublic !== savedInfo.isPublic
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
    if (event === 'minigameDescription') {
      const described = payload as MiniGameDescription
      setDescription(described)
      if (described.protocol === MINIGAME_EDITOR_PROTOCOL) setCurrent(valuesOf(described))
    } else if (event === 'minigameValues') {
      setCurrent(payload as MiniGameValues)
    } else if (event === 'minigameView') {
      setIsFull((payload as MiniGameView).full)
    } else if (event === 'minigameWorkSaved') {
      invalidateWorks()
      invalidateStories()
      invalidateImages()
      setWorksVersion((v) => v + 1)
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
  }, [])

  const send = useCallback(
    (command: MiniGameCommand) => {
      // Shown at once; Unity answers with what it kept (minigameValues)
      setCurrent((before) => applied(before, command))
      if (command.type === 'save') setSaveState('saving')
      // "Guardado" goes away with the next change
      else setSaveState((before) => (before === 'saved' ? 'idle' : before))
      if (command.type === 'takeThumbnail' || command.type === 'useSplashThumbnail') setThumbState('taking')
      const origin = new URL(url, window.location.href).origin
      frame.current?.contentWindow?.postMessage({ source: 'fabulab-web', action: 'editor', command }, origin)
    },
    [url],
  )

  return (
    <>
      <UnityAppOverlay
        url={url}
        source="fabulab-editor"
        label="Editor"
        texts={texts}
        onClose={close}
        onMessage={onMessage}
        frameRef={frame}
        layout={description && !isFull ? 'split' : 'full'}
        info={
          description &&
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
            />
          ) : (
            <p className="minigame-editor-notice">Hay una versión nueva del editor. Recargá la página para usarla.</p>
          ))
        }
      />
      {isLeaving && <LeaveDialog onStay={stay} onLeave={onClose} />}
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
