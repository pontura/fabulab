import { useEffect, useRef } from 'react'

interface Props {
  onStay: () => void
  onLeave: () => void
}

// Asked when the minigame editor is closed with changes not saved
export function LeaveDialog({ onStay, onLeave }: Props) {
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
        <p className="leave-dialog-text">Vas a perder los cambios del juego.</p>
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
