import { MapPin } from 'lucide-react'
import { useState } from 'react'
import { DoctorAvatar } from './DoctorAvatar'
import { link, useSite } from './site'

export function DoctorsPage({ query }: { query: URLSearchParams }) {
  const { doctors, locations, departments, cityName } = useSite()
  const [name, setName] = useState('')
  const [department, setDepartment] = useState(query.get('department') ?? '')
  const [city, setCity] = useState(Number(query.get('city')) || 0)
  const [visit, setVisit] = useState(query.get('visit') ?? '')

  const online = visit === 'Online'
  const text = name.trim().toLowerCase()
  const inDepartment = doctors.filter((d) =>
    (!department || d.department === department)
    && (visit !== 'InPerson' || d.locationId !== null)
    && (!text || `${d.name} ${d.specialty}`.toLowerCase().includes(text)))
  const shown = inDepartment.filter((d) => online || !city || d.locationId === city)

  return (
    <div className="wrap page">
      <h1>Find a doctor</h1>
      <div className="filters panel">
        <label>
          Doctor or speciality
          <input type="search" value={name} onChange={(e) => setName(e.target.value)} />
        </label>
        <label>
          Appointment type
          <select value={visit} onChange={(e) => setVisit(e.target.value)}>
            <option value="">Hospital or online</option>
            <option value="InPerson">Hospital visit</option>
            <option value="Online">Online consultation</option>
          </select>
        </label>
        <label>
          Department
          <select value={department} onChange={(e) => setDepartment(e.target.value)}>
            <option value="">All departments</option>
            {departments.map((d) => <option key={d}>{d}</option>)}
          </select>
        </label>
        {!online && (
          <label>
            City
            <select value={city} onChange={(e) => setCity(Number(e.target.value))}>
              <option value={0}>All cities</option>
              {locations.map((l) => <option key={l.id} value={l.id}>{l.name}</option>)}
            </select>
          </label>
        )}
      </div>

      <p className="hint" role="status">{shown.length} {shown.length === 1 ? 'doctor' : 'doctors'}</p>

      {shown.length === 0 && (
        <div className="notice">
          <p>
            {inDepartment.length > 0
              ? `No ${department} doctor matches in ${cityName(city)}, but there are doctors in other cities.`
              : 'No doctors match your search.'}
          </p>
          {inDepartment.length > 0
            ? <button className="secondary" onClick={() => setCity(0)}>Show all cities</button>
            : <button className="secondary" onClick={() => { setName(''); setDepartment(''); setCity(0) }}>Clear search</button>}
        </div>
      )}

      <ul className="doctors">
        {shown.map((d) => (
          <li key={d.id}>
            <DoctorAvatar name={d.name} />
            <div>
              <h2>{d.name}</h2>
              <p>{d.specialty}, {d.department}</p>
              {d.locationId && <p className="place"><MapPin size={16} aria-hidden="true" /> {cityName(d.locationId)}</p>}
            </div>
            <div className="actions">
              {d.locationId && !online && (
                <a className="button" href={link('book', { doctor: d.id, visit: 'InPerson' })}
                  aria-label={`Book a hospital visit with ${d.name}`}>Book a visit</a>
              )}
              {visit !== 'InPerson' && (
                <a className={online ? 'button' : 'button secondary'} href={link('book', { doctor: d.id, visit: 'Online' })}
                  aria-label={`Consult online with ${d.name}`}>Consult online</a>
              )}
            </div>
          </li>
        ))}
      </ul>
    </div>
  )
}
