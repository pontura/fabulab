interface Props {
  onClick: () => void
  // A full button of the main color (the player), instead of a small link
  prominent?: boolean
}

// Opens a work of another artist in the editor, that saves it as a new work of the one signed in: "Hacer mi versión",
// with a pencil
export function MakeMyVersionLink({ onClick, prominent }: Props) {
  return (
    <button
      type="button"
      className={prominent ? 'button button-primary make-version-button' : 'creators-modify'}
      onClick={onClick}
    >
      <svg viewBox="0 0 24 24" width={prominent ? 22 : 18} height={prominent ? 22 : 18} aria-hidden="true">
        <path
          d="M4 20h4L19 9l-4-4L4 16v4zM13.5 6.5l4 4"
          fill="none"
          stroke="currentColor"
          strokeWidth="2.2"
          strokeLinejoin="round"
          strokeLinecap="round"
        />
      </svg>
      Hacer mi versión
    </button>
  )
}
