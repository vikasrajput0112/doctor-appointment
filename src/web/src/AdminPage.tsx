import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { AdminBookings } from './AdminBookings'
import { AdminDoctors } from './AdminDoctors'
import { AdminWalkIn } from './AdminWalkIn'
import { api, ApiError } from './api'

const screens = [['', 'Bookings'], ['walk-in', 'Walk-in patient'], ['doctors', 'Doctors']]

/** Staff screens. The API refuses all of their requests without a login, so hiding them here is only for show. */
export function AdminPage({ screen, onDoctorsChanged }: { screen: string; onDoctorsChanged: () => void }) {
  // undefined while checking, null when signed out
  const [username, setUsername] = useState<string | null>()
  const [error, setError] = useState('')

  /** Gives the message to show for a failed request, and returns to the login form if the session has ended. */
  const explain = useCallback((e: unknown) => {
    if (e instanceof ApiError && e.status === 401) {
      setError('Your session has ended. Please sign in again.')
      setUsername(null)
    }
    return (e as Error).message
  }, [])

  useEffect(() => {
    api.admin.me().then(
      (admin) => setUsername(admin.username),
      (e: Error) => {
        setUsername(null)
        if (!(e instanceof ApiError && e.status === 401)) setError(e.message)
      },
    )
  }, [])

  async function signOut() {
    try {
      await api.admin.logout()
      setError('')
      setUsername(null)
    } catch (e) {
      setError(explain(e))
    }
  }

  if (username === undefined) return <p className="wrap page">Loading…</p>
  if (username === null) {
    return <Login initialError={error} onSignedIn={(name) => { setError(''); setUsername(name) }} />
  }
  return (
    <div className="wrap page wide">
      <div className="staff-bar">
        <nav aria-label="Staff">
          {screens.map(([to, text]) => (
            <a key={to} href={to ? `#/admin/${to}` : '#/admin'} aria-current={screen === to ? 'page' : undefined}>{text}</a>
          ))}
        </nav>
        <div className="actions">
          <span>Signed in as {username}</span>
          <button className="secondary" onClick={signOut}>Sign out</button>
        </div>
      </div>
      {error && <p className="error" role="alert">{error}</p>}
      {screen === 'doctors' ? <AdminDoctors explain={explain} onChanged={onDoctorsChanged} />
        : screen === 'walk-in' ? <AdminWalkIn explain={explain} />
          : <AdminBookings explain={explain} />}
    </div>
  )
}

function Login({ initialError, onSignedIn }: { initialError: string; onSignedIn: (username: string) => void }) {
  const [error, setError] = useState(initialError)
  const [busy, setBusy] = useState(false)

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    setBusy(true)
    setError('')
    try {
      onSignedIn((await api.admin.login(String(form.get('username')), String(form.get('password')))).username)
    } catch (e) {
      setError((e as Error).message)
      setBusy(false)
    }
  }

  return (
    <form className="login panel" onSubmit={submit}>
      <h1>Staff login</h1>
      <label>User ID<input name="username" required maxLength={50} autoComplete="username" autoCapitalize="none" /></label>
      <label>Password<input name="password" type="password" required maxLength={200} autoComplete="current-password" /></label>
      <button type="submit" disabled={busy}>{busy ? 'Signing in…' : 'Sign in'}</button>
      {error && <p className="error" role="alert">{error}</p>}
    </form>
  )
}
