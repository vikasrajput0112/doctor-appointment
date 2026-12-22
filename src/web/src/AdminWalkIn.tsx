import { useState, type FormEvent } from 'react'
import { api, ApiError } from './api'
import { addDays, formatDateTime } from './format'
import { useSite } from './site'
import { SlotPicker, useSlots } from './SlotPicker'

export function AdminWalkIn({ explain }: { explain: (e: unknown) => string }) {
  const { clinic, doctors, locations, departments, cityName } = useSite()
  const [city, setCity] = useState(0)
  const [department, setDepartment] = useState('')
  const [chosenDoctorId, setDoctorId] = useState<number>()
  const [date, setDate] = useState(clinic.today)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const [done, setDone] = useState('')

  const matching = doctors.filter((d) =>
    d.locationId !== null && (!city || d.locationId === city) && (!department || d.department === department))
  const doctor = matching.length === 1 ? matching[0] : matching.find((d) => d.id === chosenDoctorId)
  const { slots, slot, setSlot, reload } = useSlots(api.admin.slots, doctor?.id, date, (e) => setError(explain(e)))

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!doctor || !slot) return
    const formElement = event.currentTarget
    const form = new FormData(formElement)
    setSaving(true)
    setError('')
    setDone('')
    try {
      const booked = await api.admin.addWalkIn({
        doctorId: doctor.id,
        startUtc: slot,
        patientName: String(form.get('name')),
        patientPhone: String(form.get('phone')),
        patientEmail: String(form.get('email')).trim() || null,
      })
      setDone(`${booked.patientName} is booked with ${booked.doctorName}, ${formatDateTime(booked.startUtc, clinic.timeZone)}.`)
      for (const name of ['name', 'phone', 'email']) (formElement.elements.namedItem(name) as HTMLInputElement).value = ''
      await reload()
    } catch (e) {
      setError(explain(e))
      if (e instanceof ApiError && e.status === 409) await reload()
    }
    setSaving(false)
  }

  return (
    <form className="staff-form" onSubmit={submit}>
      <h1>Walk-in patient</h1>
      {done && <p className="success" role="status">{done}</p>}
      <fieldset className="panel" disabled={saving}>
        <legend>Patient</legend>
        <div className="row">
          <label>Full name<input name="name" required minLength={2} maxLength={100} autoComplete="off" /></label>
          <label>
            Phone
            <input name="phone" type="tel" required maxLength={20} autoComplete="off"
              pattern="\+?[0-9][0-9 \-]{8,18}" title="At least 9 digits, for example +91 9876543210" />
          </label>
          <label>Email (optional)<input name="email" type="email" maxLength={254} autoComplete="off" /></label>
        </div>
      </fieldset>
      <fieldset className="panel" disabled={saving}>
        <legend>Doctor and time</legend>
        <div className="row">
          <label>
            City
            <select value={city} onChange={(e) => setCity(Number(e.target.value))}>
              <option value={0}>All cities</option>
              {locations.map((l) => <option key={l.id} value={l.id}>{l.name}</option>)}
            </select>
          </label>
          <label>
            Department
            <select value={department} onChange={(e) => setDepartment(e.target.value)}>
              <option value="">All departments</option>
              {departments.map((d) => <option key={d}>{d}</option>)}
            </select>
          </label>
          <label>
            Doctor
            <select required value={doctor?.id ?? ''} disabled={!matching.length}
              onChange={(e) => setDoctorId(Number(e.target.value))}>
              <option value="" disabled>{matching.length ? 'Choose a doctor' : 'No doctor matches'}</option>
              {matching.map((d) => (
                <option key={d.id} value={d.id}>{d.name} ({d.specialty}, {cityName(d.locationId)})</option>
              ))}
            </select>
          </label>
          <label>
            Date
            <input type="date" required value={date} min={clinic.today}
              max={addDays(clinic.today, clinic.maxDaysAhead)} onChange={(e) => setDate(e.target.value)} />
          </label>
        </div>
        {!doctor && <p className="hint">Choose a doctor to see free times.</p>}
        {slots && <SlotPicker slots={slots} chosen={slot} onChoose={setSlot} timeZone={clinic.timeZone} />}
      </fieldset>
      {error && <p className="error" role="alert">{error}</p>}
      <button type="submit" className="cta" disabled={!slot || saving}>{saving ? 'Saving…' : 'Book walk-in patient'}</button>
    </form>
  )
}
