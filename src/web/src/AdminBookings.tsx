import { useEffect, useState } from 'react'
import { api, type AdminAppointment } from './api'
import { ConfirmDialog } from './ConfirmDialog'
import { addDays, formatShort } from './format'
import { useSite } from './site'

const REFRESH_SECONDS = 30

export function AdminBookings({ explain }: { explain: (e: unknown) => string }) {
  const { clinic } = useSite()
  const [from, setFrom] = useState(clinic.today)
  const [to, setTo] = useState(addDays(clinic.today, clinic.maxDaysAhead))
  const [rows, setRows] = useState<AdminAppointment[]>()
  const [error, setError] = useState('')
  const [search, setSearch] = useState('')
  const [city, setCity] = useState('')
  const [visit, setVisit] = useState('')
  const [status, setStatus] = useState('')
  const [asking, setAsking] = useState<{ row: AdminAppointment; action: 'cancel' | 'delete' }>()
  const [version, setVersion] = useState(0)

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
        if (current) setError(explain(e))
      }
    }
    void load()
    const timer = setInterval(load, REFRESH_SECONDS * 1000)
    return () => {
      current = false
      clearInterval(timer)
    }
  }, [from, to, version, explain])

  async function confirm() {
    if (!asking) return
    const { row, action } = asking
    await (action === 'cancel' ? api.admin.cancelAppointment(row.id) : api.admin.deleteAppointment(row.id))
    setAsking(undefined)
    setVersion((v) => v + 1)
  }

  const text = search.trim().toLowerCase()
  const shown = rows?.filter((r) =>
    (!city || r.location === city) && (!visit || r.visitType === visit) && (!status || r.status === status)
    && (!text || [r.patientName, r.patientPhone, r.patientEmail, r.doctorName, r.department]
      
      .some((value) => value?.toLowerCase().includes(text))))
  const cities = [...new Set(rows?.flatMap((r) => r.location ?? []))].sort()

  return (
    <>
      <h1>Bookings</h1>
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
                    <th>Visit</th><th>Status</th><th>Booked on</th><th>Action</th>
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
                      <td>
                        <span className="nowrap">{formatShort(r.createdUtc, clinic.timeZone)}</span>
                        <small>{r.addedBy ? `Walk-in, by ${r.addedBy}` : 'By patient'}</small>
                      </td>
                      <td>
                        {r.status === 'Confirmed' && new Date(r.startUtc) > new Date()
                          ? <button className="secondary small" onClick={() => setAsking({ row: r, action: 'cancel' })}>Cancel</button>
                          : <button className="danger small" onClick={() => setAsking({ row: r, action: 'delete' })}>Delete</button>}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </>
      )}

      {asking?.action === 'cancel' && (
        <ConfirmDialog title={`Cancel ${asking.row.patientName}’s appointment?`} confirmText="Cancel appointment"
          onConfirm={confirm} onClose={() => setAsking(undefined)} explain={explain}>
          <p>The time becomes free for other patients. {asking.row.patientEmail
            ? `We will email ${asking.row.patientEmail}.`
            : `There is no email address, so please call ${asking.row.patientPhone}.`}</p>
        </ConfirmDialog>
      )}
      {asking?.action === 'delete' && (
        <ConfirmDialog title={`Delete ${asking.row.patientName}’s booking?`} confirmText="Delete booking"
          onConfirm={confirm} onClose={() => setAsking(undefined)} explain={explain}>
          <p>Use this when the patient did not come. The booking of {formatShort(asking.row.startUtc, clinic.timeZone)} with{' '}
            {asking.row.doctorName} will be removed permanently. This cannot be undone.</p>
        </ConfirmDialog>
      )}
    </>
  )
}
