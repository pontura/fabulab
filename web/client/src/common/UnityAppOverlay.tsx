import { useEffect, useRef, useState, type ReactNode, type RefObject } from 'react'
import { auth } from '../firebase'

// The full screen Unity WebGL builds that run the app as the signed in user (the editor, the minigames).
// Each opening loads Unity again. The build tells this page how it goes with
// postMessage({ source, event: 'opened' | 'closed' | 'error' })

type Status = 'checking' | 'loading' | 'ready' | 'error' | 'missing' | 'signedOut'

// The user signed in here, given to Unity (FirebaseRestHostSession reads it from this window)
declare global {
  interface Window {
    fabulabHostSession?: { refreshToken: string; uid: string; email: string | null; anonymous: boolean }
  }
}

interface Props {
  // Page of the Unity build, with its parameters. null: closed
  url: string | null
  // The "source" of the messages of the build
  source: string
  label: string
  texts: { missing: string; error: string; signedOut: string }
  // The build was left
  onClose: () => void
  // full: the whole window, left with the back button of the app once open (the editor).
  // player: like the story player, a square frame with a close button always shown (the minigames)
  // card: the build in the top 2/3 of a column and info under it, with a close button always shown (the character view)
  // split: the build in a square and info (the editor of the page) taking the rest, with a close button always shown.
  // It can change between full and split while open: the build is not loaded again.
  // split-wide: as split, with the build as wide as it can be (the story editor, landscape)
  layout?: 'full' | 'player' | 'card' | 'split' | 'split-wide'
  // player, card and split only: shown next to / under the frame (ex: the name and creators of the minigame)
  info?: ReactNode
  // split and split-wide only: shown under the build, always in sight (ex: the timeline of the story)
  below?: ReactNode
  // With below only: the parts of the build that are not shown, at its top and bottom, as fractions of its height
  // (ex: the bands of Unity around the story, where the tools now in the page were)
  frameCrop?: { top: number; bottom: number }
  // Every message of the build (also the ones handled here), with its payload
  onMessage?: (event: string, payload: unknown) => void
  // Guests (anonymous users) open it too, as themselves (the minigames). Else they are asked to sign in (the editor)
  allowGuests?: boolean
  // The build works on its own and is never shown (ex: the profile photo): the loading stays over it, with the
  // steps it tells, until it closes
  hidden?: boolean
  // full: the close button and Escape stay once open (a build without its own back button, ex: the character view)
  closable?: boolean
  // Gets the iframe of the build, to send it messages
  frameRef?: RefObject<HTMLIFrameElement>
}

export function UnityAppOverlay({
  url,
  source,
  label,
  texts,
  onClose,
  layout = 'full',
  info,
  below,
  frameCrop,
  onMessage: onAppMessage,
  allowGuests = false,
  hidden = false,
  closable = false,
  frameRef,
}: Props) {
  const isPlayer = layout === 'player'
  const isSplit = layout === 'split' || layout === 'split-wide'
  // The page offers the way out (else the app does, with its back button)
  const pageCloses = isPlayer || isSplit || closable || layout === 'card'
  const ownFrame = useRef<HTMLIFrameElement>(null)
  const iframe = frameRef ?? ownFrame
  const closeButton = useRef<HTMLButtonElement>(null)
  const [src, setSrc] = useState<string | null>(null)
  const [status, setStatus] = useState<Status>('checking')
  // What the loading is doing now (ex: "Descargando… 4.2 de 18 MB"), told by the build
  const [step, setStep] = useState<string | null>(null)
  // The app already told its own step: the generic ones of the template must not replace it
  const appStepShown = useRef(false)
  // When it was asked to open (performance.now), for the log of how long it takes
  const openedAt = useRef(0)
  const open = url !== null

  useEffect(() => {
    if (!url) {
      setSrc(null)
      delete window.fabulabHostSession
      return
    }
    const user = auth.currentUser
    // Guests (anonymous users) are asked to sign in before opening it, unless they can use it
    if (!user || (user.isAnonymous && !allowGuests)) {
      setStatus('signedOut')
      return
    }
    let current = true
    setStep(null)
    appStepShown.current = false
    openedAt.current = performance.now()
    // Unity starts loading at once; that the build exists is checked at the same time (not before: one request less
    // to wait for). Missing, its status covers the frame
    window.fabulabHostSession = {
      refreshToken: user.refreshToken,
      uid: user.uid,
      email: user.email,
      anonymous: user.isAnonymous,
    }
    setStatus('loading')
    setSrc(url)
    isUnityBuild(url).then((built) => {
      if (current && !built) {
        setSrc(null)
        setStatus('missing')
      }
    })
    return () => {
      current = false
    }
  }, [url, allowGuests])

  useEffect(() => {
    const origin = url ? new URL(url, window.location.href).origin : null
    function onMessage(e: MessageEvent) {
      if (e.origin !== origin || e.source !== iframe.current?.contentWindow) return
      const data = e.data as { source?: string; event?: string; payload?: LoadingPayload }
      if (!data) return
      // The template of the build (WebGLTemplates/FabulabPlayer) reports its own loading as the story player does
      if (data.source === 'fabulab-story-player') {
        switch (data.event) {
          case 'progress':
            if (data.payload && !appStepShown.current) setStep(describeProgress(data.payload))
            break
          case 'ready':
            // Unity started: now the app loads the data of the user
            console.info(`${label}: Unity started in ${seconds(openedAt.current)}`)
            if (!appStepShown.current) setStep('Abriendo…')
            break
          case 'error':
            console.error(`${label} error`, data.payload?.message)
            setStatus('error')
            break
        }
        return
      }
      if (data.source !== source) return
      if (data.event) onAppMessage?.(data.event, data.payload)
      switch (data.event) {
        case 'loading':
          if (data.payload?.message) {
            appStepShown.current = true
            setStep(data.payload.message)
          }
          break
        case 'opened':
          console.info(`${label}: opened in ${seconds(openedAt.current)}`)
          setStatus('ready')
          break
        case 'closed':
          onClose()
          break
        case 'error':
          console.error(`${label} error`, data.payload?.message)
          setStatus('error')
          break
      }
    }
    window.addEventListener('message', onMessage)
    return () => window.removeEventListener('message', onMessage)
  }, [url, source, label, onClose, onAppMessage, iframe])

  useEffect(() => {
    if (!open) return
    const overflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    // As the story player: Escape closes it (while the page has the focus, not the game)
    function onKey(e: KeyboardEvent) {
      if (e.key === 'Escape') onClose()
    }
    if (pageCloses) {
      // player: not the close button, Space would press it instead of reaching the game (the game gets the focus
      // once it is ready)
      if (!isPlayer) closeButton.current?.focus()
      // split: Escape also closes the lists of its fields, it would close the editor with them
      if (!isSplit) document.addEventListener('keydown', onKey)
    }
    return () => {
      document.body.style.overflow = overflow
      document.removeEventListener('keydown', onKey)
    }
  }, [open, pageCloses, isSplit, isPlayer, onClose])

  // player: once open, the keys go to the game (ex: Space for PLAY)
  useEffect(() => {
    if (isPlayer && status === 'ready') iframe.current?.focus()
  }, [isPlayer, status, iframe])

  if (!open) return null

  // The build in a view with something under it. The view and the stage are always there (else, without a box of
  // their own): moving the iframe to another parent would load the build again
  const isStaged = isSplit && !!below
  const crop = isStaged ? frameCrop : undefined
  const visible = crop ? 1 - crop.top - crop.bottom : 1
  // As tall as the build needs for its shown part to fill the view
  const cropStyle = crop ? { top: `${(-100 * crop.top) / visible}%`, height: `${100 / visible}%` } : undefined

  const frame = (
    <>
      {src && (
        <iframe
          ref={iframe}
          className={isPlayer ? 'player-frame is-game' : layout === 'card' ? 'card-overlay-iframe' : 'editor-frame'}
          style={cropStyle}
          src={src}
          title={label}
          allow="autoplay; fullscreen"
        />
      )}
      {status !== 'ready' || hidden ? statusView() : null}
    </>
  )

  function statusView() {
    return (
      <div className="player-status">
        {status === 'missing' && <p>{texts.missing}</p>}
        {status === 'error' && <p>{texts.error}</p>}
        {status === 'signedOut' && <p>{texts.signedOut}</p>}
        {(status === 'checking' || status === 'loading' || status === 'ready') && (
          <div className="loading-steps">
            <div className="spinner" aria-label="Cargando" />
            {step && (
              <p className="loading-step" aria-live="polite">
                {step}
              </p>
            )}
          </div>
        )}
      </div>
    )
  }

  const closeView = (
    <button ref={closeButton} type="button" className="player-close" onClick={onClose} aria-label="Cerrar">
      <svg viewBox="0 0 24 24" width="26" height="26" aria-hidden="true">
        <path d="M6 6l12 12M18 6L6 18" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" />
      </svg>
    </button>
  )

  // card: the build in the top 2/3 of a column (the whole width in portrait, narrower than tall in landscape), and
  // info in the third under it
  if (layout === 'card')
    return (
      <div
        className="card-overlay"
        role="dialog"
        aria-modal="true"
        aria-label={label}
        // Landscape: a click around the column closes it
        onMouseDown={(e) => e.target === e.currentTarget && onClose()}
      >
        <div className="card-overlay-box">
          <div className="card-overlay-frame">{frame}</div>
          <div className="card-overlay-info">{info}</div>
          {closeView}
        </div>
      </div>
    )

  return (
    <div
      className={
        isPlayer
          ? 'player-overlay is-open'
          : isSplit
            ? `editor-overlay is-split ${layout === 'split-wide' ? 'is-wide' : ''}`
            : 'editor-overlay'
      }
      role="dialog"
      aria-modal="true"
      aria-label={label}
    >
      <div className={isStaged ? 'editor-stage' : 'editor-contents'}>
        <div className={isStaged ? 'editor-view' : 'editor-contents'}>{frame}</div>
        {isStaged && status === 'ready' && <div className="editor-below">{below}</div>}
      </div>

      {isPlayer && info}
      {isSplit && status === 'ready' && <div className="editor-panel">{info}</div>}

      {/* full: once open, it is left with the back button of the app (it asks before losing changes) */}
      {(pageCloses || status !== 'ready' || hidden) && closeView}
    </div>
  )
}

// A step of the loading: the download and start of the build (from its template), or a message of the app
interface LoadingPayload {
  message?: string
  stage?: 'download' | 'starting'
  progress?: number
  loaded?: number
  total?: number
}

// Seconds since a performance.now() time, for the logs ("2.35s")
function seconds(since: number): string {
  return `${((performance.now() - since) / 1000).toFixed(2)}s`
}

function megabytes(bytes: number) {
  return (bytes / (1024 * 1024)).toFixed(bytes < 10 * 1024 * 1024 ? 1 : 0)
}

function describeProgress({ stage, progress = 0, loaded = 0, total = 0 }: LoadingPayload): string {
  if (stage !== 'download') return 'Preparando…'
  if (total > 0) return `Descargando… ${megabytes(loaded)} de ${megabytes(total)} MB`
  return `Descargando… ${Math.floor((progress / 0.9) * 100)}%`
}

// The dev server answers any missing page with the site itself: check that it is the Unity build
async function isUnityBuild(url: string): Promise<boolean> {
  try {
    const response = await fetch(url, { cache: 'no-cache' })
    if (!response.ok) return false
    return (await response.text()).includes('createUnityInstance')
  } catch {
    return false
  }
}
