import { CircleCheck, CircleX } from 'lucide-react'
import { useEffect, useState } from 'react'
import { api, ApiError, type Appointment } from './api'
import { formatDateTime } from './format'
import { link, useSite } from './site'

export function ManagePage({ token }: { token: string }) {
  const { clinic } = useSite()
  const [appointment, setAppointment] = useState<Appointment>()
  const [error, setError] = useState('')
  const [asking, setAsking] = useState(false)
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    api.appointment(token).then(setAppointment, (e: Error) =>
      setError(e instanceof ApiError && e.status === 404 ? 'We could not find this appointment.' : e.message))
  }, [token])

  async function cancel() {
    setBusy(true)
    setError('')
    try {
      await api.cancel(token)
      setAppointment((a) => a && { ...a, status: 'Cancelled' })
    } catch (e) {
      setError((e as Error).message)
    }
    setAsking(false)
    setBusy(false)
  }

  const upcoming = appointment?.status === 'Confirmed' && new Date(appointment.startUtc) > new Date()

  const cancelled = appointment?.status === 'Cancelled'

  return (
    <div className="wrap page narrow">
      {!appointment && !error && <p>Loading…</p>}
      {!appointment && error && <h1>Appointment</h1>}
      {appointment && (
        <section className="panel ticket">
          <div className={cancelled ? 'result cancelled' : 'result'}>
            {cancelled ? <CircleX size={40} aria-hidden="true" /> : <CircleCheck size={40} aria-hidden="true" />}
            <h1>{cancelled ? 'Appointment cancelled' : 'Appointment confirmed'}</h1>
          </div>
          <dl>
            <dt>Patient</dt><dd>{appointment.patientName}</dd>
            <dt>Doctor</dt><dd>{appointment.doctorName} ({appointment.specialty})</dd>
            <dt>Visit</dt>
            <dd>
              {appointment.visitType === 'Online'
                ? 'Online consultation'
                : `At the hospital${appointment.location ? ` in ${appointment.location}` : ''}`}
            </dd>
            <dt>Time</dt><dd>{formatDateTime(appointment.startUtc, clinic.timeZone)}</dd>
          </dl>
          {upcoming && appointment.visitType === 'Online' && (
            <p>We will contact you with the details for joining your consultation.</p>
          )}
          {upcoming && <p>We are emailing you a confirmation. Its link opens this page again.</p>}
        </section>
      )}
      {error && <p className="error" role="alert">{error}</p>}
      <div className="actions">
        {asking ? (
          <>
            <span>Cancel this appointment?</span>
            <button className="danger" disabled={busy} onClick={cancel}>Yes, cancel it</button>
            <button className="secondary" disabled={busy} onClick={() => setAsking(false)}>Keep it</button>
          </>
        ) : (
          <>
            <a className="button" href={link('book')}>Book another appointment</a>
            {upcoming && <button className="secondary" onClick={() => setAsking(true)}>Cancel appointment</button>}
          </>
        )}
      </div>
    </div>
  )
}
