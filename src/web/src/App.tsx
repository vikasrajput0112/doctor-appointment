import { useEffect, useState } from 'react'
import { api, type Clinic } from './api'
import { BookingPage } from './BookingPage'
import { ManagePage } from './ManagePage'

/** The booking link looks like /#/booking/TOKEN. The part after # is never sent to the web server. */
const readToken = () => window.location.hash.match(/^#\/booking\/(\w+)$/)?.[1]

export function App() {
  const [token, setToken] = useState(readToken)
  const [clinic, setClinic] = useState<Clinic>()
  const [error, setError] = useState('')

  useEffect(() => {
    const onChange = () => setToken(readToken())
    window.addEventListener('hashchange', onChange)
    api.clinic().then(setClinic, (e: Error) => setError(e.message))
    return () => window.removeEventListener('hashchange', onChange)
  }, [])

  return (
    <>
      <header>
        <a href="#/">{clinic?.name ?? 'Appointments'}</a>
      </header>
      <main>
        {error && <p className="error" role="alert">{error}</p>}
        {!clinic && !error && <p>Loading…</p>}
        {clinic && (token
          ? <ManagePage key={token} token={token} clinic={clinic} />
          : <BookingPage clinic={clinic} />)}
      </main>
    </>
  )
}
