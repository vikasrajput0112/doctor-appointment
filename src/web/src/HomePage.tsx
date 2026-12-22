import { Building2, CalendarCheck, MapPin, Search, Video } from 'lucide-react'
import { useEffect, useState, type FormEvent } from 'react'
import type { VisitType } from './api'
import { departmentDetails } from './departments'
import { HospitalScene } from './HospitalScene'
import { link, useSite } from './site'

export function HomePage({ section }: { section?: string }) {
  const { clinic, doctors, locations, departments } = useSite()

  useEffect(() => {
    if (section) document.getElementById(section)?.scrollIntoView()
  }, [section])

  return (
    <>
      <section className="hero">
        <div className="wrap hero-grid">
          <div className="hero-text">
            <h1>See the right doctor, at the hospital or from home</h1>
            <p>
              {departments.length} departments in {locations.length} cities across Uttar Pradesh. Choose a free time and
              your appointment is confirmed straight away.
            </p>
            <a className="button cta" href={link('book')}>Book an appointment</a>
          </div>
          <HospitalScene />
        </div>
      </section>

      <div className="wrap"><Finder /></div>

      <section className="wrap band" id="departments">
        <h2>Departments</h2>
        <p className="lead">Not sure which one you need? Start with General Medicine.</p>
        <ul className="departments">
          {departments.map((name) => {
            const { icon: Icon, about } = departmentDetails(name)
            return (
              <li key={name}>
                <a href={link('doctors', { department: name })}>
                  <Icon size={28} strokeWidth={1.75} />
                  <span><strong>{name}</strong>{about}</span>
                </a>
              </li>
            )
          })}
        </ul>
      </section>

      <section className="tinted">
        <div className="wrap band ways">
          <h2>Two ways to see a doctor</h2>
          <article>
            <Building2 size={36} strokeWidth={1.5} />
            <h3>Visit the hospital</h3>
            <p>Best when the doctor needs to examine you, or you may need a test or a procedure.</p>
            <a href={link('doctors', { visit: 'InPerson' })}>Find a doctor to visit</a>
          </article>
          <article>
            <Video size={36} strokeWidth={1.5} />
            <h3>Consult online</h3>
            <p>Good for follow-ups, advice and reports. See a doctor from any of our cities without travelling.</p>
            <a href={link('doctors', { visit: 'Online' })}>Find an online doctor</a>
          </article>
        </div>
      </section>

      <section className="wrap band" id="locations">
        <h2>Our hospitals</h2>
        <p className="lead">Choose a city to see the doctors there.</p>
        <ul className="cities">
          {locations.map((city) => {
            const here = doctors.filter((d) => d.locationId === city.id)
            return (
              <li key={city.id}>
                <a href={link('doctors', { city: city.id })}>
                  <MapPin size={22} strokeWidth={1.75} />
                  <span><strong>{city.name}</strong>{here.map((d) => d.department).join(', ')}</span>
                </a>
              </li>
            )
          })}
        </ul>
      </section>

      <section className="wrap band questions">
        <h2>Before you book</h2>
        <div>
          <details>
            <summary>Do I need an account?</summary>
            <p>No. You only need your name, email and phone number.</p>
          </details>
          <details>
            <summary>How will I know my appointment is confirmed?</summary>
            <p>You will see it on screen as soon as you book, and we will email you the details. We also send a reminder
              the day before if you book more than 24 hours ahead.</p>
          </details>
          <details>
            <summary>Can I cancel?</summary>
            <p>Yes, at any time before it starts. Open the link in your confirmation email and choose Cancel appointment.</p>
          </details>
          <details>
            <summary>How far ahead can I book?</summary>
            <p>Up to {clinic.maxDaysAhead} days.</p>
          </details>
        </div>
      </section>

      <section className="closing">
        <div className="wrap">
          <CalendarCheck size={40} strokeWidth={1.5} />
          <h2>Ready to see a doctor?</h2>
          <a className="button cta" href={link('book')}>Book an appointment</a>
        </div>
      </section>
    </>
  )
}

function Finder() {
  const { departments, locations } = useSite()
  const [visit, setVisit] = useState<VisitType>('InPerson')

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    window.location.hash = link('doctors', {
      visit, department: String(form.get('department') ?? ''), city: String(form.get('city') ?? ''),
    })
  }

  return (
    <form className="finder" onSubmit={submit} aria-label="Find a doctor">
      <label>
        Appointment type
        <select value={visit} onChange={(e) => setVisit(e.target.value as VisitType)}>
          <option value="InPerson">Hospital visit</option>
          <option value="Online">Online consultation</option>
        </select>
      </label>
      <label>
        Department
        <select name="department">
          <option value="">All departments</option>
          {departments.map((d) => <option key={d}>{d}</option>)}
        </select>
      </label>
      {visit === 'InPerson' && (
        <label>
          City
          <select name="city">
            <option value="">All cities</option>
            {locations.map((l) => <option key={l.id} value={l.id}>{l.name}</option>)}
          </select>
        </label>
      )}
      <button type="submit"><Search size={20} aria-hidden="true" /> Find doctors</button>
    </form>
  )
}
