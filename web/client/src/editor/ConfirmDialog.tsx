import { useEffect, useRef } from 'react'

interface Props {
  title: string
  text: string
  confirmLabel: string
  onCancel: () => void
  onConfirm: () => void
}

// Asks before doing something that cannot be undone (ex: deleting a story or a scene of it)
export function ConfirmDialog({ title, text, confirmLabel, onCancel, onConfirm }: Props) {
  const cancel = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    cancel.current?.focus()
    function onKey(e: KeyboardEvent) {
      if (e.key === 'Escape') onCancel()
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [onCancel])

  return (
    <div className="work-dialog-backdrop leave-dialog" onMouseDown={(e) => e.target === e.currentTarget && onCancel()}>
      <div className="work-dialog" role="alertdialog" aria-modal="true" aria-labelledby="confirm-dialog-title">
        <h2 id="confirm-dialog-title" className="work-dialog-heading">
          {title}
        </h2>
        <p className="leave-dialog-text">{text}</p>
        <div className="work-dialog-actions">
          <button ref={cancel} type="button" className="button button-nav" onClick={onCancel}>
            Cancelar
          </button>
          <button type="button" className="button button-danger" onClick={onConfirm}>
            {confirmLabel}
          </button>
        </div>
      </div>
    </div>
  )
}
