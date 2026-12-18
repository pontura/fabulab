import { useEffect, useRef } from 'react'
import type { MiniGamePart, PartWork, PartWorkKind } from './minigameEditor'
import { WorkGrid } from './WorkGrid'

interface Props {
  // What it is picked for
  title: string
  kind: MiniGamePart['kind']
  // The one it has now
  selected: PartWork | null
  onPick: (work: PartWork) => void
  // Makes a new one
  onCreate: (kind: PartWorkKind) => void
  onClose: () => void
}

// Chooses a work for a part of the minigame: the ones of the artist first (also the private ones), then the public
// ones of the others, the most liked first
export function WorkPicker({ title, kind, selected, onPick, onCreate, onClose }: Props) {
  const panel = useRef<HTMLDivElement>(null)

  useEffect(() => {
    panel.current?.focus()
    function onKey(e: KeyboardEvent) {
      if (e.key === 'Escape') onClose()
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [onClose])

  return (
    <div className="work-dialog-backdrop" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div
        ref={panel}
        className="work-dialog photo-dialog work-picker"
        role="dialog"
        aria-modal="true"
        aria-labelledby="work-picker-title"
        tabIndex={-1}
      >
        <button type="button" className="work-dialog-close" onClick={onClose} aria-label="Cerrar">
          <svg viewBox="0 0 24 24" width="22" height="22" aria-hidden="true">
            <path d="M6 6l12 12M18 6L6 18" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" />
          </svg>
        </button>
        <h2 id="work-picker-title" className="work-dialog-heading">
          {title}
        </h2>

        <WorkGrid kind={kind} selected={selected} onPick={onPick} onCreate={onCreate} />
      </div>
    </div>
  )
}
