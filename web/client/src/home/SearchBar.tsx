import { useState } from 'react'
import type { Tag } from '../data/workActions'

interface Props {
  text: string
  onTextChange: (text: string) => void
  // Without tags, it only searches by name
  tags: Tag[]
  chosenTags: string[]
  onChosenTagsChange: (tags: string[]) => void
}

// Search at the top of a tab: a text that looks in the names (and tags) of the works, and the tags to filter by.
// The tags are folded: only the chosen ones are shown (each can be taken away), and a button opens all of them
export function SearchBar({ text, onTextChange, tags, chosenTags, onChosenTagsChange }: Props) {
  const [isOpen, setIsOpen] = useState(false)
  const toggle = (id: string) =>
    onChosenTagsChange(chosenTags.includes(id) ? chosenTags.filter((t) => t !== id) : [...chosenTags, id])
  // In the order of the list. A chosen tag that is not in it (ex: the list changed) is not shown
  const chosen = tags.filter((tag) => chosenTags.includes(tag.id))

  return (
    <div className="search" role="search">
      <div className="search-row">
        <div className="search-field">
          <svg className="search-icon" viewBox="0 0 24 24" width="22" height="22" aria-hidden="true">
            <circle cx="10.5" cy="10.5" r="6.5" fill="none" stroke="currentColor" strokeWidth="2.4" />
            <path d="M15.5 15.5L20 20" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" />
          </svg>
          <input
            className="field search-input"
            type="search"
            value={text}
            onChange={(e) => onTextChange(e.target.value)}
            placeholder={tags.length > 0 ? 'Buscar por nombre o tag' : 'Buscar por nombre'}
            aria-label="Buscar"
          />
          {text && (
            <button
              type="button"
              className="search-clear"
              onClick={() => onTextChange('')}
              aria-label="Borrar búsqueda"
            >
              <svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true">
                <path d="M6 6l12 12M18 6L6 18" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" />
              </svg>
            </button>
          )}
        </div>
        {tags.length > 0 && (
          <button
            type="button"
            className={`search-tags-toggle ${chosen.length > 0 ? 'has-chosen' : ''}`}
            aria-expanded={isOpen}
            onClick={() => setIsOpen((open) => !open)}
          >
            Tags
            {chosen.length > 0 && <span className="search-tags-count">{chosen.length}</span>}
            <svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true" className={isOpen ? 'is-open' : ''}>
              <path
                d="M6 9l6 6 6-6"
                fill="none"
                stroke="currentColor"
                strokeWidth="2.6"
                strokeLinecap="round"
                strokeLinejoin="round"
              />
            </svg>
          </button>
        )}
      </div>
      {tags.length > 0 && isOpen && (
        <div className="search-tags" aria-label="Filtrar por tags">
          {tags.map((tag) => (
            <button
              key={tag.id}
              type="button"
              className={`chip ${chosenTags.includes(tag.id) ? 'is-on' : ''}`}
              aria-pressed={chosenTags.includes(tag.id)}
              onClick={() => toggle(tag.id)}
            >
              {tag.name}
            </button>
          ))}
        </div>
      )}
      {!isOpen && chosen.length > 0 && (
        <div className="search-tags" aria-label="Tags elegidos">
          {chosen.map((tag) => (
            <button
              key={tag.id}
              type="button"
              className="chip is-on search-tag-chosen"
              onClick={() => toggle(tag.id)}
              aria-label={`Sacar el tag ${tag.name}`}
            >
              {tag.name}
              <svg viewBox="0 0 24 24" width="14" height="14" aria-hidden="true">
                <path d="M6 6l12 12M18 6L6 18" stroke="currentColor" strokeWidth="3" strokeLinecap="round" />
              </svg>
            </button>
          ))}
        </div>
      )}
    </div>
  )
}
