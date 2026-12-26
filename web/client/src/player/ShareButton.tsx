import { useEffect, useState } from 'react'

// What can be shared: the paths are the ones of the share function (functions/index.js), which answers them with
// the name and the thumbnail of the work for WhatsApp and the like, and sends people on to the player
const kinds = {
  story: { path: 'historia', text: '¡Mirá esta historia en Fabulab!' },
  minigame: { path: 'juego', text: '¡Jugá este juego en Fabulab!' },
}

// Seconds the "copied" notice stays
const COPIED_SECONDS = 2.5

interface Props {
  kind: keyof typeof kinds
  workId: string
  title: string
  className?: string
}

export function shareUrl(kind: keyof typeof kinds, workId: string): string {
  return `${window.location.origin}/${kinds[kind].path}/${encodeURIComponent(workId)}`
}

// Shares the link of a work: with the share menu of the device (phones: WhatsApp and the rest), or else copying
// the link
export function ShareButton({ kind, workId, title, className }: Props) {
  const [copied, setCopied] = useState(false)

  useEffect(() => {
    if (!copied) return
    const timer = window.setTimeout(() => setCopied(false), COPIED_SECONDS * 1000)
    return () => window.clearTimeout(timer)
  }, [copied])

  async function share() {
    const url = shareUrl(kind, workId)
    const data = { title, text: kinds[kind].text, url }
    if (navigator.share && (!navigator.canShare || navigator.canShare(data))) {
      try {
        await navigator.share(data)
        return
      } catch (e) {
        // Closed by the artist: nothing to do
        if (e instanceof DOMException && e.name === 'AbortError') return
      }
    }
    try {
      await navigator.clipboard.writeText(url)
      setCopied(true)
    } catch (e) {
      console.error('Could not copy the link', e)
      window.prompt('Copiá este link:', url)
    }
  }

  return (
    <button
      type="button"
      className={className ?? 'share-button'}
      onClick={share}
      aria-label={copied ? 'Link copiado' : 'Compartir'}
      title="Compartir"
    >
      <svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true">
        <path
          d="M12 3v12M7 8l5-5 5 5M5 13v6a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2v-6"
          fill="none"
          stroke="currentColor"
          strokeWidth="2.4"
          strokeLinecap="round"
          strokeLinejoin="round"
        />
      </svg>
      {copied && <span className="share-copied">¡Link copiado!</span>}
    </button>
  )
}
