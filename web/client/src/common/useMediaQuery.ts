import { useEffect, useState } from 'react'

// Phones: narrow (portrait) or low (landscape). The editors show less around the build there
export const COMPACT_SCREEN = '(max-width: 760px), (max-height: 500px)'

// Whether the media query matches now, and again every time that changes (rotating the phone, resizing the window)
export function useMediaQuery(query: string): boolean {
  const [matches, setMatches] = useState(() => window.matchMedia(query).matches)

  useEffect(() => {
    const list = window.matchMedia(query)
    const update = () => setMatches(list.matches)
    update()
    list.addEventListener('change', update)
    return () => list.removeEventListener('change', update)
  }, [query])

  return matches
}
