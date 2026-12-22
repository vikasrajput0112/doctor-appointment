import { Building2, Video } from 'lucide-react'
import { useEffect, useState, type FormEvent } from 'react'
import { api, ApiError, type VisitType } from './api'
import { DoctorAvatar } from './DoctorAvatar'
import { addDays, formatDateTime } from './format'
import { useSite } from './site'
import { SlotPicker, useSlots } from './SlotPicker'

/** The address can choose a doctor in advance: #/book?doctor=5&visit=Online */
export function BookingPage({ query }: { query: URLSearchParams }) {
  const { clinic, doctors, locations, departments, cityName } = useSite()
  const requested = doctors.find((d) => d.id === Number(query.get('doctor')))
  const [visitType, setVisitType] = useState<VisitType>(query.get('visit') === 'Online' ? 'Online' : 'InPerson')
  const [locationId, setLocationId] = useState<number>()
  const [department, setDepartment] = useState(requested?.department ?? '')
  const [chosenDoctorId, setDoctorId] = useState(requested?.id)
  const [date, setDate] = useState(clinic.today)
  const [error, setError] = useState('')
  const [saving, setSaving] = useState(false)

  const inPerson = visitType === 'InPerson'
  const inDepartment = doctors.filter(
    (d) => (!department || d.department === department) && (!inPerson || d.locationId !== null))
  // The city only matters for hospital visits. Online patients can see any doctor.
  const matching = inDepartment.filter((d) => !inPerson || !locationId || d.locationId === locationId)
  // A doctor picked earlier stops counting once the other choices rule them out.
  const doctor = matching.length === 1 ? matching[0] : matching.find((d) => d.id === chosenDoctorId)
  const doctorId = doctor?.id
  const otherCities = [...new Set(inDepartment.map((d) => d.locationId))]

  const { slots, slot, setSlot, reload } = useSlots(api.slots, doctorId, date, (e) => setError(e.message))
  useEffect(() => setError(''), [doctorId, date])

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
      if (e instanceof ApiError && e.status === 409) await reload()
    }
  }

  const place = inPerson ? `Hospital visit${doctor ? ` in ${cityName(doctor.locationId)}` : ''}` : 'Online consultation'

  return (
    <div className="wrap page">
      <h1>Book an appointment</h1>
      <form className="booking" onSubmit={submit}>
        <div>
          <fieldset className="panel" disabled={saving}>
            <legend>How would you like to see the doctor?</legend>
            <div className="choices visit">
              <label className="choice">
                <input type="radio" name="visit" checked={inPerson} onChange={() => setVisitType('InPerson')} />
                <span><Building2 size={22} aria-hidden="true" /> Visit the hospital</span>
              </label>
              <label className="choice">
                <input type="radio" name="visit" checked={!inPerson} onChange={() => setVisitType('Online')} />
                <span><Video size={22} aria-hidden="true" /> Online consultation</span>
              </label>
            </div>
          </fieldset>

          <fieldset className="panel" disabled={saving}>
            <legend>Choose a doctor</legend>
            <div className="row">
              {inPerson && (
                <label>
                  City
                  <select value={locationId ?? ''} onChange={(e) => setLocationId(Number(e.target.value) || undefined)}>
                    <option value="">All cities</option>
                    {locations.map((l) => <option key={l.id} value={l.id}>{l.name}</option>)}
                  </select>
                </label>
              )}
              <label>
                Department
                <select value={department} onChange={(e) => setDepartment(e.target.value)}>
                  <option value="">All departments</option>
                  {departments.map((d) => <option key={d}>{d}</option>)}
                </select>
              </label>
            </div>
            <label>
              Doctor
              <select required value={doctorId ?? ''} disabled={!matching.length}
                onChange={(e) => setDoctorId(Number(e.target.value))}>
                <option value="" disabled>Choose a doctor</option>
                {matching.map((d) => (
                  <option key={d.id} value={d.id}>
                    {d.name} ({d.specialty}{inPerson && `, ${cityName(d.locationId)}`})
                  </option>
                ))}
              </select>
            </label>
            {inPerson && locationId && !matching.length && (
              <div className="notice" role="status">
                <p>There is no {department} doctor in {cityName(locationId)}. You can choose:</p>
                <div className="actions">
                  {department && otherCities.map((id) => (
                    <button key={id} type="button" className="secondary" onClick={() => setLocationId(id!)}>
                      Visit in {cityName(id)}
                    </button>
                  ))}
                  <button type="button" className="secondary" onClick={() => setVisitType('Online')}>
                    Consult online
                  </button>
                </div>
              </div>
            )}
          </fieldset>

          <fieldset className="panel" disabled={saving}>
            <legend>Choose a date and time</legend>
            <label className="date">
              Date
              <input type="date" required value={date} min={clinic.today}
                max={addDays(clinic.today, clinic.maxDaysAhead)} onChange={(e) => setDate(e.target.value)} />
            </label>
            {!doctorId && <p className="hint">Choose a doctor to see free times.</p>}
            {doctorId && date && !slots && !error && <p className="hint">Loading times…</p>}
            {slots && <SlotPicker slots={slots} chosen={slot} onChoose={setSlot} timeZone={clinic.timeZone} />}
          </fieldset>

          {/* Hidden rather than removed, so typed details survive if the slot is taken and another is needed. */}
          <fieldset className="panel" hidden={!slot} disabled={saving}>
            <legend>Patient details</legend>
            <label>Full name<input name="name" required minLength={2} maxLength={100} autoComplete="name" /></label>
            <div className="row">
              <label>Email<input name="email" type="email" required maxLength={254} autoComplete="email" /></label>
              <label>
                Phone
                <input name="phone" type="tel" required maxLength={20} autoComplete="tel"
                  pattern="\+?[0-9][0-9 \-]{8,18}" title="At least 9 digits, for example +91 9876543210" />
              </label>
            </div>
          </fieldset>
        </div>

        <aside className="panel summary" aria-label="Your appointment">
          <h2>Your appointment</h2>
          {doctor ? (
            <div className="who">
              <DoctorAvatar name={doctor.name} />
              <p><strong>{doctor.name}</strong>{doctor.specialty}</p>
            </div>
          ) : <p className="hint">No doctor chosen yet</p>}
          <dl>
            <dt>Visit</dt><dd>{place}</dd>
            <dt>Time</dt><dd>{slot ? formatDateTime(slot, clinic.timeZone) : 'Not chosen yet'}</dd>
          </dl>
          {error && <p className="error" role="alert">{error}</p>}
          <button type="submit" className="cta" disabled={!slot || saving}>{saving ? 'Booking…' : 'Confirm booking'}</button>
        </aside>
      </form>
    </div>
  )
}
