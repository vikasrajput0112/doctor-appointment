/** Times are always shown in the clinic's time zone, wherever the patient is. */
export const formatTime = (utc: string, timeZone: string) =>
  new Date(utc).toLocaleTimeString('en-IN', { timeZone, hour: 'numeric', minute: '2-digit' })

export const formatDateTime = (utc: string, timeZone: string) =>
  new Date(utc).toLocaleString('en-IN', {
    timeZone, weekday: 'long', day: 'numeric', month: 'long', year: 'numeric', hour: 'numeric', minute: '2-digit',
  })
