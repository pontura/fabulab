import { useEffect, useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { multiUpdate, readPath } from '../../rtdb'
import type { UserRecord } from '../../types'

export function UsersPage() {
  const navigate = useNavigate()
  const [users, setUsers] = useState<UserRecord[]>([])
  const [loading, setLoading] = useState(true)
  const [search, setSearch] = useState('')
  const [syncing, setSyncing] = useState(false)

  useEffect(() => {
    readPath<Record<string, UserRecord>>('users').then((data) => {
      setUsers(data ? Object.values(data) : [])
      setLoading(false)
    })
  }, [])

  const filtered = useMemo(() => {
    const q = search.toLowerCase()
    return users.filter(
      (u) => !q || (u.username ?? '').toLowerCase().includes(q) || (u.email ?? '').toLowerCase().includes(q),
    )
  }, [users, search])

  // The public list of artists (artists/{uid}): the web fills it when each one signs in. This adds the ones that
  // did not sign in to the web yet, and updates the names (the likes are kept)
  async function syncArtists() {
    if (!window.confirm('¿Copiar el nombre de todos los usuarios a la lista pública de Artistas?')) return
    setSyncing(true)
    try {
      const updates: Record<string, string> = {}
      for (const u of users) {
        const name = (u.username ?? '').trim()
        if (u.uid && name) updates[`artists/${u.uid}/username`] = name.slice(0, 60)
      }
      await multiUpdate(updates)
      window.alert(`Listo: ${Object.keys(updates).length} artistas.`)
    } catch (e) {
      console.error(e)
      window.alert('No se pudo sincronizar: ' + (e instanceof Error ? e.message : String(e)))
    } finally {
      setSyncing(false)
    }
  }

  return (
    <div>
      <h1 className="page-title">Usuarios</h1>
      <div className="toolbar">
        <input placeholder="Buscar por username o email…" value={search} onChange={(e) => setSearch(e.target.value)} />
        <span>{filtered.length} usuarios</span>
        <button className="btn" disabled={loading || syncing} onClick={syncArtists}>
          {syncing ? 'Sincronizando…' : 'Sincronizar artistas'}
        </button>
      </div>

      {loading ? (
        <p>Cargando…</p>
      ) : (
        <table>
          <thead>
            <tr>
              <th>Username</th>
              <th>Email</th>
              <th>UID</th>
            </tr>
          </thead>
          <tbody>
            {filtered.map((u) => (
              <tr key={u.uid} className="clickable" onClick={() => navigate(`/users/${u.uid}`)}>
                <td>{u.username || '—'}</td>
                <td>{u.email}</td>
                <td>{u.uid}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  )
}
