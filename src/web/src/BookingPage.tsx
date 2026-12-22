import { useCallback, useEffect, useRef, useState, type FormEvent } from 'react'
import { api, ApiError, type Clinic, type Doctor, type Location, type VisitType } from './api'
import { formatDateTime, formatTime } from './format'

function addDays(date: string, days: number) {
  const d = new Date(`${date}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() + days)
  return d.toISOString().slice(0, 10)
}

export function BookingPage({ clinic }: { clinic: Clinic }) {
  const [doctors, setDoctors] = useState<Doctor[]>()
  const [locations, setLocations] = useState<Location[]>()
  const [visitType, setVisitType] = useState<VisitType>('InPerson')
  const [locationId, setLocationId] = useState<number>()
  const [chosenDepartment, setDepartment] = useState('')
  const [chosenDoctorId, setDoctorId] = useState<number>()
  const [date, setDate] = useState(clinic.today)
  const [slots, setSlots] = useState<string[]>()
  const [slot, setSlot] = useState<string>()
  const [error, setError] = useState('')
  const [saving, setSaving] = useState(false)
  const latestRequest = useRef(0)

  // Online patients can see any doctor; in-person patients see the doctors in their chosen city.
  const inPerson = visitType === 'InPerson'
  const reachable = (doctors ?? []).filter((d) => !inPerson || (locationId && d.locationId === locationId))
  const departments = [...new Set(reachable.map((d) => d.department))].sort()
  // A department or doctor picked earlier stops counting once the other choices rule it out.
  const department = departments.includes(chosenDepartment) ? chosenDepartment : ''
  const matching = reachable.filter((d) => !department || d.department === department)
  const doctorId = (matching.length === 1 ? matching[0] : matching.find((d) => d.id === chosenDoctorId))?.id
  const city = locations?.find((l) => l.id === locationId)?.name

  useEffect(() => {
    Promise.all([api.doctors(), api.locations()]).then(
      ([doctorList, locationList]) => {
        setDoctors(doctorList)
        setLocations(locationList)
      },
      (e: Error) => setError(e.message),
    )
  }, [])

  const loadSlots = useCallback(async () => {
    // Ignore a slow reply for a doctor or date the patient has already moved away from.
    const request = ++latestRequest.current
    setSlots(undefined)
    setSlot(undefined)
    if (!doctorId || !date) return
    try {
      const result = await api.slots(doctorId, date)
      if (request === latestRequest.current) setSlots(result)
    } catch (e) {
      if (request === latestRequest.current) setError((e as Error).message)
    }
  }, [doctorId, date])

  useEffect(() => {
    setError('')
    void loadSlots()
  }, [loadSlots])

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!doctorId || !slot) return
    const form = new FormData(event.currentTarget)
    setSaving(true)
    setError('')
    try {
      const booked = await api.book({
        doctorId,
        visitType,
        startUtc: slot,
        patientName: String(form.get('name')),
        patientEmail: String(form.get('email')),
        patientPhone: String(form.get('phone')),
      })
      window.location.hash = `#/booking/${booked.token}`
    } catch (e) {
      setError((e as Error).message)
      setSaving(false)
      if (e instanceof ApiError && e.status === 409) await loadSlots()
    }
  }

  return (
    <>
      <h1>Book an appointment</h1>
      {doctors?.length === 0 && <p>No doctors are available for online booking yet.</p>}

      <form onSubmit={submit}>
        <fieldset className="first" disabled={saving}>
          <legend>How would you like to see the doctor?</legend>
          <div className="slots wide">
            <label className="slot">
              <input type="radio" name="visit" checked={inPerson} onChange={() => setVisitType('InPerson')} />
              <span>Visit the hospital</span>
            </label>
            <label className="slot">
              <input type="radio" name="visit" checked={!inPerson} onChange={() => setVisitType('Online')} />
              <span>Online consultation</span>
            </label>
          </div>
        </fieldset>

        <div className="row">
          {inPerson && (
            <label>
              City
              <select required value={locationId ?? ''} disabled={saving}
                onChange={(e) => setLocationId(Number(e.target.value))}>
                <option value="" disabled>Choose a city</option>
                {locations?.map((l) => <option key={l.id} value={l.id}>{l.name}</option>)}
              </select>
            </label>
          )}
          <label>
            Department
            <select value={department} disabled={saving || !reachable.length}
              onChange={(e) => setDepartment(e.target.value)}>
              <option value="">All departments</option>
              {departments.map((d) => <option key={d}>{d}</option>)}
            </select>
          </label>
          <label>
            Doctor
            <select required value={doctorId ?? ''} disabled={saving || !reachable.length}
              onChange={(e) => setDoctorId(Number(e.target.value))}>
              <option value="" disabled>Choose a doctor</option>
              {matching.map((d) => <option key={d.id} value={d.id}>{d.name} ({d.specialty})</option>)}
            </select>
          </label>
          <label>
            Date
            <input type="date" required value={date} disabled={saving} min={clinic.today}
              max={addDays(clinic.today, clinic.maxDaysAhead)} onChange={(e) => setDate(e.target.value)} />
          </label>
        </div>
        {city && inPerson && (
          <p className="hint">
            {reachable.length ? `These are the departments in ${city}.` : `No doctors are available in ${city} yet.`}{' '}
            For any other department, choose online consultation.
          </p>
        )}

        <fieldset disabled={saving}>
          <legend>Available times</legend>
          {doctors && !doctorId && (
            <p className="hint">Choose {inPerson && !locationId ? 'a city and doctor' : 'a doctor'} to see free times.</p>
          )}
          {doctorId && date && !slots && !error && <p>Loading times…</p>}
          {slots?.length === 0 && <p>No free times on this date. Please try another day.</p>}
          <div className="slots">
            {slots?.map((s) => (
              <label key={s} className="slot">
                <input type="radio" name="slot" required checked={s === slot} onChange={() => setSlot(s)} />
                <span>{formatTime(s, clinic.timeZone)}</span>
              </label>
            ))}
          </div>
        </fieldset>

        {/* Hidden rather than removed, so typed details survive if the slot is taken and another is needed. */}
        <fieldset hidden={!slot} disabled={saving}>
          <legend>Your details</legend>
          {slot && (
            <p>{formatDateTime(slot, clinic.timeZone)}, {inPerson ? `at the hospital in ${city}` : 'online consultation'}</p>
          )}
          <label>Full name<input name="name" required minLength={2} maxLength={100} autoComplete="name" /></label>
          <label>Email<input name="email" type="email" required maxLength={254} autoComplete="email" /></label>
          <label>
            Phone
            <input name="phone" type="tel" required maxLength={20} autoComplete="tel"
              pattern="\+?[0-9][0-9 \-]{8,18}" title="At least 9 digits, for example +91 9876543210" />
          </label>
          <button type="submit">{saving ? 'Booking…' : 'Confirm booking'}</button>
        </fieldset>
        {error && <p className="error" role="alert">{error}</p>}
      </form>
    </>
  )
}
