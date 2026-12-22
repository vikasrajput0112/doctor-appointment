/** Times are always shown in the clinic's time zone, wherever the patient is. */
export const formatTime = (utc: string, timeZone: string) =>
  new Date(utc).toLocaleTimeString('en-IN', { timeZone, hour: 'numeric', minute: '2-digit' })

export const formatDateTime = (utc: string, timeZone: string) =>
  new Date(utc).toLocaleString('en-IN', {
    timeZone, weekday: 'long', day: 'numeric', month: 'long', year: 'numeric', hour: 'numeric', minute: '2-digit',
  })

export const formatShort = (utc: string, timeZone: string) =>
  new Date(utc).toLocaleString('en-IN', {
    timeZone, day: 'numeric', month: 'short', year: 'numeric', hour: 'numeric', minute: '2-digit',
  })

/** Adds days to a YYYY-MM-DD date. */
export function addDays(date: string, days: number) {
  const d = new Date(`${date}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() + days)
  return d.toISOString().slice(0, 10)
}
