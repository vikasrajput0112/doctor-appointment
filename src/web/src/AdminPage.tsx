import { useEffect, useState, type FormEvent } from 'react'
import { api, ApiError, type AdminAppointment, type Clinic } from './api'
import { addDays, formatShort } from './format'

const REFRESH_SECONDS = 30

export function AdminPage({ clinic }: { clinic: Clinic }) {
  // undefined while checking, null when signed out
  const [username, setUsername] = useState<string | null>()
  const [error, setError] = useState('')

  useEffect(() => {
    api.admin.me().then(
      (admin) => setUsername(admin.username),
      (e: Error) => {
        setUsername(null)
        if (!(e instanceof ApiError && e.status === 401)) setError(e.message)
      },
    )
  }, [])

  if (username === undefined) return <p className="wrap page">Loading…</p>
  if (username === null) {
    return <Login initialError={error} onSignedIn={(name) => { setError(''); setUsername(name) }} />
  }
  return (
    <Bookings clinic={clinic} username={username}
      onSignedOut={(message) => { setError(message); setUsername(null) }} />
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

function Bookings({ clinic, username, onSignedOut }: {
  clinic: Clinic
  username: string
  onSignedOut: (message: string) => void
}) {
  const [from, setFrom] = useState(clinic.today)
  const [to, setTo] = useState(addDays(clinic.today, clinic.maxDaysAhead))
  const [rows, setRows] = useState<AdminAppointment[]>()
  const [error, setError] = useState('')
  const [search, setSearch] = useState('')
  const [city, setCity] = useState('')
  const [visit, setVisit] = useState('')
  const [status, setStatus] = useState('')

  // Load now, then again every 30 seconds so new bookings and cancellations appear by themselves.
  useEffect(() => {
    if (!from || !to) return
    let current = true
    const load = async () => {
      try {
        const result = await api.admin.appointments(from, to)
        if (!current) return
        setRows(result)
        setError('')
      } catch (e) {
        if (!current) return
        if (e instanceof ApiError && e.status === 401) onSignedOut('Your session has ended. Please sign in again.')
        else setError((e as Error).message)
      }
    }
    void load()
    const timer = setInterval(load, REFRESH_SECONDS * 1000)
    return () => {
      current = false
      clearInterval(timer)
    }
    // onSignedOut is recreated on every render of the parent and must not restart the timer.
  }, [from, to])

  async function signOut() {
    try {
      await api.admin.logout()
      onSignedOut('')
    } catch (e) {
      if (e instanceof ApiError && e.status === 401) onSignedOut('')
      else setError((e as Error).message)
    }
  }

  const text = search.trim().toLowerCase()
  const shown = rows?.filter((r) =>
    (!city || r.location === city) && (!visit || r.visitType === visit) && (!status || r.status === status)
    && (!text || [r.patientName, r.patientPhone, r.patientEmail, r.doctorName, r.department]
      .some((value) => value.toLowerCase().includes(text))))
  const cities = [...new Set(rows?.flatMap((r) => r.location ?? []))].sort()

  return (
    <div className="wrap page wide">
      <div className="title">
        <h1>Bookings</h1>
        <div className="actions">
          <span>Signed in as {username}</span>
          <button className="secondary" onClick={signOut}>Sign out</button>
        </div>
      </div>

      <div className="filters panel">
        <label>From<input type="date" value={from} max={to} onChange={(e) => setFrom(e.target.value)} /></label>
        <label>To<input type="date" value={to} min={from} onChange={(e) => setTo(e.target.value)} /></label>
        <label>
          City
          <select value={city} onChange={(e) => setCity(e.target.value)}>
            <option value="">All cities</option>
            {/* Keep the chosen city listed even when the dates no longer include a booking there. */}
            {[...new Set([...cities, ...(city ? [city] : [])])].map((c) => <option key={c}>{c}</option>)}
          </select>
        </label>
        <label>
          Visit
          <select value={visit} onChange={(e) => setVisit(e.target.value)}>
            <option value="">All visits</option>
            <option value="InPerson">Hospital</option>
            <option value="Online">Online</option>
          </select>
        </label>
        <label>
          Status
          <select value={status} onChange={(e) => setStatus(e.target.value)}>
            <option value="">All statuses</option>
            <option>Confirmed</option>
            <option>Cancelled</option>
          </select>
        </label>
        <label>
          Search
          <input type="search" placeholder="Patient, phone or doctor" value={search}
            onChange={(e) => setSearch(e.target.value)} />
        </label>
      </div>

      {error && <p className="error" role="alert">{error}</p>}
      {!shown && !error && <p>Loading…</p>}
      {shown && (
        <>
          <p className="hint">
            {shown.length} {shown.length === 1 ? 'booking' : 'bookings'}. Updates every {REFRESH_SECONDS} seconds.
          </p>
          {shown.length > 0 && (
            <div className="table panel" tabIndex={0} role="region" aria-label="Bookings">
              <table>
                <thead>
                  <tr>
                    <th>Appointment</th><th>Patient</th><th>Contact</th><th>Doctor</th>
                    <th>Visit</th><th>Status</th><th>Booked on</th>
                  </tr>
                </thead>
                <tbody>
                  {shown.map((r) => (
                    <tr key={r.id}>
                      <td className="nowrap">{formatShort(r.startUtc, clinic.timeZone)}</td>
                      <td>{r.patientName}</td>
                      <td><span className="nowrap">{r.patientPhone}</span><small>{r.patientEmail}</small></td>
                      <td>{r.doctorName}<small>{r.department}</small></td>
                      <td>{r.visitType === 'Online' ? 'Online' : 'Hospital'}<small>{r.location}</small></td>
                      <td><span className={`status ${r.status.toLowerCase()}`}>{r.status}</span></td>
                      <td className="nowrap">{formatShort(r.createdUtc, clinic.timeZone)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </>
      )}
    </div>
  )
}
