import { useEffect, useRef } from 'react'

interface Props {
  onStay: () => void
  onLeave: () => void
  // What is lost (ex: "del juego")
  text?: string
}

// Asked when an editor of the page (minigame, story) is closed with changes not saved
export function LeaveDialog({ onStay, onLeave, text = 'Vas a perder los cambios del juego.' }: Props) {
  const stay = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    stay.current?.focus()
    function onKey(e: KeyboardEvent) {
      if (e.key === 'Escape') onStay()
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [onStay])

  return (
    <div className="work-dialog-backdrop leave-dialog" onMouseDown={(e) => e.target === e.currentTarget && onStay()}>
      <div className="work-dialog" role="alertdialog" aria-modal="true" aria-labelledby="leave-dialog-title">
        <h2 id="leave-dialog-title" className="work-dialog-heading">
          ¿Salir sin guardar?
        </h2>
        <p className="leave-dialog-text">{text}</p>
        <div className="work-dialog-actions">
          <button ref={stay} type="button" className="button button-nav" onClick={onStay}>
            Seguir editando
          </button>
          <button type="button" className="button button-danger" onClick={onLeave}>
            Salir sin guardar
          </button>
        </div>
      </div>
    </div>
  )
}
