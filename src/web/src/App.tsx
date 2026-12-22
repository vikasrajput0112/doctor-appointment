import { Menu, Phone, X } from 'lucide-react'
import { useCallback, useEffect, useState } from 'react'
import { AdminPage } from './AdminPage'
import { api } from './api'
import { BookingPage } from './BookingPage'
import { DoctorsPage } from './DoctorsPage'
import { HomePage } from './HomePage'
import { ManagePage } from './ManagePage'
import { link, SiteContext, type Site } from './site'

/**
 * Page addresses look like /#/doctors?city=1. The part after # is never sent to the web server,
 * which keeps the private link /#/booking/TOKEN out of its logs.
 */
function readRoute() {
  const [path, query = ''] = window.location.hash.replace(/^#\/?/, '').split('?')
  const [page = '', token = ''] = path.split('/')
  return { page, token, query }
}

const titles: Record<string, string> = {
  book: 'Book an appointment', doctors: 'Find a doctor', booking: 'Your appointment', admin: 'Staff',
}

export function App() {
  const [route, setRoute] = useState(readRoute)
  const [site, setSite] = useState<Site>()
  const [error, setError] = useState('')
  const [menuOpen, setMenuOpen] = useState(false)

  const load = useCallback(() => {
    setError('')
    Promise.all([api.clinic(), api.doctors(), api.locations()]).then(
      ([clinic, doctors, locations]) => setSite({ clinic, doctors, locations }),
      (e: Error) => setError(e.message),
    )
  }, [])

  useEffect(load, [load])

  useEffect(() => {
    const onChange = () => {
      setRoute(readRoute())
      setMenuOpen(false)
      window.scrollTo(0, 0)
    }
    window.addEventListener('hashchange', onChange)
    return () => window.removeEventListener('hashchange', onChange)
  }, [])

  const { page, token, query } = route
  const name = site?.clinic.name ?? ''

  useEffect(() => {
    if (name) document.title = titles[page] ? `${titles[page]} | ${name}` : name
  }, [page, name])

  const nav = [['doctors', 'Find a doctor'], ['departments', 'Departments'], ['locations', 'Our hospitals']]

  return (
    <SiteContext.Provider value={site ?? null}>
      <p className="emergency">
        <Phone size={16} aria-hidden="true" />
        <span>Medical emergency? Call <a href="tel:108">108</a> for an ambulance. Do not book online.</span>
      </p>
      <header className="site">
        <div className="wrap">
          <a className="brand" href="#/"><img src="/favicon.svg" alt="" width="36" height="36" />{name || 'Home'}</a>
          <button className="menu" aria-expanded={menuOpen} aria-controls="nav" onClick={() => setMenuOpen(!menuOpen)}>
            {menuOpen ? <X aria-hidden="true" /> : <Menu aria-hidden="true" />} Menu
          </button>
          <nav id="nav" className={menuOpen ? 'open' : undefined} aria-label="Main">
            {nav.map(([to, text]) => (
              <a key={to} href={link(to)} aria-current={page === to ? 'page' : undefined}
                onClick={() => document.getElementById(to)?.scrollIntoView()}>{text}</a>
            ))}
            <a className="button cta" href={link('book')}>Book an appointment</a>
          </nav>
        </div>
      </header>

      <main>
        {error && (
          <div className="wrap page">
            <h1>We can’t load this page right now</h1>
            <p role="alert">{error}</p>
            <button onClick={load}>Try again</button>
          </div>
        )}
        {!site && !error && <p className="wrap page">Loading…</p>}
        {/* Keys restart a page when its address changes, so it picks up the new choices. */}
        {site && (
          page === 'admin' ? <AdminPage screen={token} onDoctorsChanged={load} />
            : page === 'booking' && token ? <ManagePage key={token} token={token} />
              : page === 'book' ? <BookingPage key={query} query={new URLSearchParams(query)} />
                : page === 'doctors' ? <DoctorsPage key={query} query={new URLSearchParams(query)} />
                  : <HomePage section={page} />
        )}
      </main>

      <footer className="site">
        <div className="wrap">
          <div>
            <strong>{name}</strong>
            <p>Hospital visits and online consultations across Uttar Pradesh.</p>
          </div>
          <nav aria-label="Footer">
            {nav.map(([to, text]) => (
              <a key={to} href={link(to)} onClick={() => document.getElementById(to)?.scrollIntoView()}>{text}</a>
            ))}
            <a href={link('book')}>Book an appointment</a>
            <a href={link('admin')}>Staff login</a>
          </nav>
          <p>In an emergency, call 108 for an ambulance or 112 for all emergency services.</p>
        </div>
      </footer>
    </SiteContext.Provider>
  )
}
