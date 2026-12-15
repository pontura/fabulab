import { useEffect, useMemo, useState } from 'react'
import { UserAvatar } from '../common/UserAvatar'
import { loadArtists, type ArtistMeta } from '../data/artists'
import { useHomeActions } from './HomeActions'
import { LikeButton } from './LikeButton'
import { makeSearchFilter } from './search'
import { SearchBar } from './SearchBar'

// Artists added each time "Ver más" is pressed
const PAGE_SIZE = 30

// All the artists, the most liked first: each one can be liked, and opens its page. A search by name on top
export function ArtistsSection() {
  const { openUser } = useHomeActions()
  const [artists, setArtists] = useState<ArtistMeta[] | null>(null)
  const [error, setError] = useState(false)
  const [searchText, setSearchText] = useState('')
  const [visible, setVisible] = useState(PAGE_SIZE)
  const filter = useMemo(() => makeSearchFilter(searchText, [], []), [searchText])
  const shown = useMemo(() => (artists && filter ? artists.filter(filter) : artists), [artists, filter])

  useEffect(() => {
    let current = true
    loadArtists()
      .then((result) => current && setArtists(result))
      .catch((e) => {
        console.error('Could not load the artists', e)
        if (current) setError(true)
      })
    return () => {
      current = false
    }
  }, [])

  // Another search: from the first page
  useEffect(() => setVisible(PAGE_SIZE), [searchText])

  return (
    <section className="section">
      <div className="section-header">
        <h2 className="section-title">Artistas</h2>
      </div>

      <SearchBar text={searchText} onTextChange={setSearchText} tags={[]} chosenTags={[]} onChosenTagsChange={() => {}} />

      {error && <p className="section-message">No pudimos cargar los artistas. Probá de nuevo en un rato.</p>}

      {!error && shown === null && (
        <div className="artist-grid" aria-busy="true">
          {Array.from({ length: 10 }, (_, i) => (
            <div key={i} className="artist-card is-placeholder">
              <div className="artist-avatar" />
              <div className="story-title-placeholder" />
            </div>
          ))}
        </div>
      )}

      {shown && shown.length === 0 && (
        <p className="section-message">
          {filter && artists && artists.length > 0 ? 'Ningún artista se llama así.' : 'Todavía no hay artistas.'}
        </p>
      )}

      {shown && shown.length > 0 && (
        <>
          <ul className="artist-grid">
            {shown.slice(0, visible).map((artist) => (
              <li key={artist.id} className="artist-card">
                <button
                  type="button"
                  className="artist-link"
                  onClick={() => openUser(artist.id)}
                  aria-label={`Ver la página de ${artist.name}`}
                >
                  <UserAvatar uid={artist.id} name={artist.name} className="artist-avatar" />
                  <span className="artist-name">{artist.name}</span>
                </button>
                <LikeButton kind="artists" workId={artist.id} likes={artist.likes} className="story-likes artist-likes" />
              </li>
            ))}
          </ul>
          {visible < shown.length && (
            <div className="section-more">
              <button className="button button-nav" type="button" onClick={() => setVisible((v) => v + PAGE_SIZE)}>
                Ver más
              </button>
            </div>
          )}
        </>
      )}
    </section>
  )
}
