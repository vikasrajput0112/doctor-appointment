import { useCallback, useEffect, useRef, useState, type FormEvent } from 'react'
import { api, ApiError, type Clinic, type Doctor } from './api'
import { formatDateTime, formatTime } from './format'

function addDays(date: string, days: number) {
  const d = new Date(`${date}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() + days)
  return d.toISOString().slice(0, 10)
}

export function BookingPage({ clinic }: { clinic: Clinic }) {
  const [doctors, setDoctors] = useState<Doctor[]>()
  const [doctorId, setDoctorId] = useState<number>()
  const [date, setDate] = useState(clinic.today)
  const [slots, setSlots] = useState<string[]>()
  const [slot, setSlot] = useState<string>()
  const [error, setError] = useState('')
  const [saving, setSaving] = useState(false)
  const latestRequest = useRef(0)

  useEffect(() => {
    api.doctors().then(
      (list) => {
        setDoctors(list)
        setDoctorId(list[0]?.id)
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
        <div className="row">
          <label>
            Doctor
            <select value={doctorId ?? ''} disabled={saving} onChange={(e) => setDoctorId(Number(e.target.value))}>
              {doctors?.map((d) => <option key={d.id} value={d.id}>{d.name} ({d.specialty})</option>)}
            </select>
          </label>
          <label>
            Date
            <input type="date" required value={date} disabled={saving} min={clinic.today}
              max={addDays(clinic.today, clinic.maxDaysAhead)} onChange={(e) => setDate(e.target.value)} />
          </label>
        </div>

        <fieldset disabled={saving}>
          <legend>Available times</legend>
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
          {slot && <p>{formatDateTime(slot, clinic.timeZone)}</p>}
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
