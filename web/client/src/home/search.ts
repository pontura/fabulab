import { useEffect, useState } from 'react'
import { loadTags, type ManagedKind, type Tag } from '../data/workActions'

// What the search looks at in a card: its name and, if it has them, its tags (ids)
export interface Searchable {
  name: string
  tags?: string[]
}

export type SearchFilter = (item: Searchable) => boolean

// Lowercase and without accents, so "canción" is found with "cancion"
function normalize(text: string): string {
  return text.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().trim()
}

// The works whose name or the name of one of their tags has the text, and that have all the tags chosen (anyTag: at
// least one of them, for tags a work has only one of, like the mechanic of a game). Undefined: nothing to filter
// (all are shown)
export function makeSearchFilter(
  text: string,
  chosenTags: string[],
  tags: Tag[],
  anyTag = false,
): SearchFilter | undefined {
  const query = normalize(text)
  if (!query && chosenTags.length === 0) return undefined
  const tagNames = new Map(tags.map((t) => [t.id, normalize(t.name)]))
  return (item) => {
    const itemTags = item.tags ?? []
    const has = (t: string) => itemTags.includes(t)
    if (chosenTags.length > 0 && !(anyTag ? chosenTags.some(has) : chosenTags.every(has))) return false
    if (!query) return true
    if (normalize(item.name).includes(query)) return true
    return itemTags.some((t) => (tagNames.get(t) ?? normalize(t)).includes(query))
  }
}

// The tags of a kind of work (none for null: works without tags, like the minigames)
export function useTags(kind: ManagedKind | null): Tag[] {
  const [tags, setTags] = useState<Tag[]>([])
  useEffect(() => {
    setTags([])
    if (!kind) return
    let current = true
    loadTags(kind)
      .then((result) => current && setTags(result))
      .catch((e) => console.error('Could not load the tags', e))
    return () => {
      current = false
    }
  }, [kind])
  return tags
}
