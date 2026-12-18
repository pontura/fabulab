import { useCallback, useEffect, useRef, useState } from 'react'
import { UnityAppOverlay } from '../common/UnityAppOverlay'
import { invalidateStories } from '../data/stories'
import { LeaveDialog } from './LeaveDialog'
import type { StoryCommand } from './storyEditor'
import { STORY_CROP, useStoryEditor } from './useStoryEditor'

interface Props {
  // The editor build, opening the story
  url: string
  texts: { missing: string; error: string; signedOut: string }
  onClose: () => void
}

// The story editor: the story (Unity) with its timeline under it, next to the panel with the works to add, the name
// and saving. The editors of its works (a new character, the background...) are the ones of Unity: while one is open,
// Unity takes the whole window
export function StoryEditorOverlay({ url, texts, onClose }: Props) {
  const frame = useRef<HTMLIFrameElement>(null)
  const [isLeaving, setIsLeaving] = useState(false)

  const post = useCallback(
    (command: StoryCommand) => {
      const origin = new URL(url, window.location.href).origin
      frame.current?.contentWindow?.postMessage({ source: 'fabulab-web', action: 'editor', command }, origin)
    },
    [url],
  )
  const story = useStoryEditor(post)
  const { state, isFull, changed, saving, reset, handleMessage } = story
  const mustAsk = changed || saving

  useEffect(() => {
    reset()
    setIsLeaving(false)
  }, [url, reset])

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

  const onMessage = useCallback(
    (event: string, payload: unknown) => {
      if (handleMessage(event, payload)) return
      // Ex: deleted. The lists of the site show it as it is now
      if (event === 'closed') invalidateStories()
    },
    [handleMessage],
  )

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
        info={story.panel}
        // The timeline: under the story, whatever the panel shows
        below={story.below}
        frameCrop={STORY_CROP}
      />
      {isLeaving && <LeaveDialog onStay={stay} onLeave={onClose} text="Vas a perder los cambios de la historia." />}
    </>
  )
}
