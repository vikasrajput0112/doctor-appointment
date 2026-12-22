import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { api, type AdminDoctor, type DoctorDetails } from './api'
import { ConfirmDialog } from './ConfirmDialog'

const DAYS = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']

const clock = (time: string) =>
  new Date(`2000-01-01T${time}`).toLocaleTimeString('en-IN', { hour: 'numeric', minute: '2-digit' })

type Props = { explain: (e: unknown) => string; onChanged: () => void }

export function AdminDoctors({ explain, onChanged }: Props) {
  const [doctors, setDoctors] = useState<AdminDoctor[]>()
  const [error, setError] = useState('')
  const [done, setDone] = useState('')
  const [search, setSearch] = useState('')
  const [showing, setShowing] = useState('active')
  const [editing, setEditing] = useState<AdminDoctor | 'new'>()
  const [leaving, setLeaving] = useState<AdminDoctor>()
  const [cancelAppointments, setCancelAppointments] = useState(true)

  const load = useCallback(() => {
    api.admin.doctors().then((list) => { setDoctors(list); setError('') }, (e) => setError(explain(e)))
  }, [explain])
  useEffect(load, [load])

  function finish(message: string) {
    setDone(message)
    setEditing(undefined)
    setLeaving(undefined)
    load()
    onChanged() // the patient pages list doctors too
  }

  async function bringBack(doctor: AdminDoctor) {
    try {
      await api.admin.onboard(doctor.id)
      finish(`${doctor.name} is back and can be booked.`)
    } catch (e) {
      setError(explain(e))
    }
  }

  if (editing) {
    return (
      <DoctorForm doctor={editing === 'new' ? undefined : editing} known={doctors ?? []} explain={explain}
        onSaved={finish} onClose={() => setEditing(undefined)} />
    )
  }

  const text = search.trim().toLowerCase()
  const shown = doctors?.filter((d) =>
    (showing === 'all' || d.isActive === (showing === 'active'))
    && (!text || [d.name, d.department, d.specialty, d.city].some((value) => value?.toLowerCase().includes(text))))

  return (
    <>
      <div className="title">
        <h1>Doctors</h1>
        <button onClick={() => { setDone(''); setEditing('new') }}>Onboard a doctor</button>
      </div>
      {done && <p className="success" role="status">{done}</p>}
      <div className="filters panel">
        <label>
          Search
          <input type="search" placeholder="Name, department or city" value={search}
            onChange={(e) => setSearch(e.target.value)} />
        </label>
        <label>
          Show
          <select value={showing} onChange={(e) => setShowing(e.target.value)}>
            <option value="active">Current doctors</option>
            <option value="left">Offboarded doctors</option>
            <option value="all">All doctors</option>
          </select>
        </label>
      </div>
      {error && <p className="error" role="alert">{error}</p>}
      {!shown && !error && <p>Loading…</p>}
      {shown && <p className="hint">{shown.length} {shown.length === 1 ? 'doctor' : 'doctors'}</p>}
      {shown && shown.length > 0 && (
        <div className="table panel" tabIndex={0} role="region" aria-label="Doctors">
          <table>
            <thead>
              <tr><th>Doctor</th><th>Department</th><th>City</th><th>Working hours</th><th>Upcoming</th><th>Action</th></tr>
            </thead>
            <tbody>
              {shown.map((d) => (
                <tr key={d.id}>
                  <td>{d.name}<small>{d.specialty}</small></td>
                  <td>{d.department}</td>
                  <td>{d.city ?? 'Online only'}</td>
                  <td>
                    {DAYS.filter((day) => d.days.includes(day)).map((day) => day.slice(0, 3)).join(', ')}
                    <small>{d.sessions.map((s) => `${clock(s.start)} to ${clock(s.end)}`).join(', ')}</small>
                  </td>
                  <td>{d.upcomingAppointments}</td>
                  <td>
                    <div className="actions tight">
                      {d.isActive ? (
                        <>
                          <button className="secondary small" aria-label={`Edit ${d.name}`}
                            onClick={() => { setDone(''); setEditing(d) }}>Edit</button>
                          <button className="danger small" aria-label={`Offboard ${d.name}`}
                            onClick={() => { setDone(''); setCancelAppointments(true); setLeaving(d) }}>Offboard</button>
                        </>
                      ) : <button className="secondary small" onClick={() => bringBack(d)}>Bring back</button>}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {leaving && (
        <ConfirmDialog title={`Offboard ${leaving.name}?`} confirmText="Offboard doctor" explain={explain}
          onClose={() => setLeaving(undefined)}
          onConfirm={async () => {
            await api.admin.offboard(leaving.id, leaving.upcomingAppointments > 0 && cancelAppointments)
            finish(`${leaving.name} has been offboarded.`)
          }}>
          <p>Patients will no longer see or book this doctor. Past bookings are kept, and you can bring the doctor back later.</p>
          {leaving.upcomingAppointments > 0 && (
            <fieldset className="options">
              <legend>
                {leaving.upcomingAppointments} upcoming {leaving.upcomingAppointments === 1 ? 'appointment' : 'appointments'}
              </legend>
              <label>
                <input type="radio" name="upcoming" checked={cancelAppointments} onChange={() => setCancelAppointments(true)} />
                Cancel them and email the patients (call any without an email address)
              </label>
              <label>
                <input type="radio" name="upcoming" checked={!cancelAppointments} onChange={() => setCancelAppointments(false)} />
                Keep them, the doctor will still see these patients
              </label>
            </fieldset>
          )}
        </ConfirmDialog>
      )}
    </>
  )
}

function DoctorForm({ doctor, known, explain, onSaved, onClose }: {
  doctor?: AdminDoctor
  known: AdminDoctor[]
  explain: (e: unknown) => string
  onSaved: (message: string) => void
  onClose: () => void
}) {
  const [onlineOnly, setOnlineOnly] = useState(doctor ? doctor.city === null : false)
  const [days, setDays] = useState(doctor?.days ?? DAYS.slice(0, 6))
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const options = (values: (string | null)[]) =>
    [...new Set(values)].filter((v) => v !== null).sort().map((v) => <option key={v} value={v} />)

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const value = (name: string) => String(form.get(name) ?? '').trim()
    const session = (n: number) => ({ start: value(`start${n}`), end: value(`end${n}`) })
    const sessions = [session(1), session(2)].filter((s) => s.start || s.end)
    if (!days.length) return setError('Choose at least one working day.')
    if (sessions.some((s) => !s.start || !s.end)) return setError('Fill in both the start and end of the second working hours, or leave both empty.')

    const details: DoctorDetails = {
      name: value('name'), department: value('department'), specialty: value('specialty'),
      city: onlineOnly ? null : value('city'), slotMinutes: Number(value('slotMinutes')), days,
      sessions: sessions.map((s) => ({ start: `${s.start.slice(0, 5)}:00`, end: `${s.end.slice(0, 5)}:00` })),
    }
    setSaving(true)
    setError('')
    try {
      if (doctor) await api.admin.updateDoctor(doctor.id, details)
      else await api.admin.addDoctor(details)
      onSaved(doctor ? `${details.name}’s details are saved.` : `${details.name} is onboarded and can be booked now.`)
    } catch (e) {
      setError(explain(e))
      setSaving(false)
    }
  }

  return (
    <form className="staff-form" onSubmit={submit}>
      <h1>{doctor ? `Edit ${doctor.name}` : 'Onboard a doctor'}</h1>
      <fieldset className="panel" disabled={saving}>
        <legend>Doctor</legend>
        <div className="row">
          <label>
            Name, as patients should see it
            <input name="name" required minLength={2} maxLength={100} placeholder="Dr. " defaultValue={doctor?.name} />
          </label>
          <label>
            Department
            <input name="department" required minLength={2} maxLength={100} list="departments" autoComplete="off"
              defaultValue={doctor?.department} />
          </label>
          <label>
            Speciality
            <input name="specialty" required minLength={2} maxLength={100} list="specialties" autoComplete="off"
              placeholder="For example Cardiologist" defaultValue={doctor?.specialty} />
          </label>
          {!onlineOnly && (
            <label>
              City
              <input name="city" required maxLength={100} list="cities" autoComplete="off"
                defaultValue={doctor?.city ?? ''} />
            </label>
          )}
        </div>
        <p className="hint">Pick a department or city from the list, or type a new one to add it.</p>
        <label className="check">
          <input type="checkbox" checked={onlineOnly} onChange={(e) => setOnlineOnly(e.target.checked)} />
          Online consultations only
        </label>
        <datalist id="departments">{options(known.map((d) => d.department))}</datalist>
        <datalist id="specialties">{options(known.map((d) => d.specialty))}</datalist>
        <datalist id="cities">{options(known.map((d) => d.city))}</datalist>
      </fieldset>

      <fieldset className="panel" disabled={saving}>
        <legend>Working hours</legend>
        <div className="days" role="group" aria-label="Working days">
          {DAYS.map((day) => (
            <label key={day} className="check">
              <input type="checkbox" checked={days.includes(day)}
                onChange={(e) => setDays(e.target.checked ? [...days, day] : days.filter((d) => d !== day))} />
              {day}
            </label>
          ))}
        </div>
        <div className="row">
          <label>From<input type="time" name="start1" required defaultValue={doctor?.sessions[0]?.start.slice(0, 5) ?? '10:00'} /></label>
          <label>To<input type="time" name="end1" required defaultValue={doctor?.sessions[0]?.end.slice(0, 5) ?? '13:00'} /></label>
        </div>
        <div className="row">
          <label>Second hours from (optional)<input type="time" name="start2" defaultValue={doctor?.sessions[1]?.start.slice(0, 5)} /></label>
          <label>To (optional)<input type="time" name="end2" defaultValue={doctor?.sessions[1]?.end.slice(0, 5)} /></label>
        </div>
        <label className="date">
          Time for each patient
          <select name="slotMinutes" defaultValue={doctor?.slotMinutes ?? 15}>
            {[...new Set([10, 15, 20, 30, 45, 60, doctor?.slotMinutes ?? 15])].sort((x, y) => x - y)
              .map((m) => <option key={m} value={m}>{m} minutes</option>)}
          </select>
        </label>
        {doctor && doctor.upcomingAppointments > 0 && (
          <p className="hint">Changes apply to new bookings. The {doctor.upcomingAppointments} already booked stay as they are.</p>
        )}
      </fieldset>
      {error && <p className="error" role="alert">{error}</p>}
      <div className="actions">
        <button type="submit" disabled={saving}>{saving ? 'Saving…' : doctor ? 'Save changes' : 'Onboard doctor'}</button>
        <button type="button" className="secondary" disabled={saving} onClick={onClose}>Go back</button>
      </div>
    </form>
  )
}
