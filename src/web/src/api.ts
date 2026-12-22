export interface Clinic { name: string; timeZone: string; today: string; maxDaysAhead: number }
export interface Location { id: number; name: string }
export interface Doctor {
  id: number
  name: string
  department: string
  specialty: string
  /** Missing for doctors who only consult online. */
  locationId: number | null
  slotMinutes: number
}
export type VisitType = 'InPerson' | 'Online'
export interface Appointment {
  token: string
  doctorName: string
  specialty: string
  startUtc: string
  endUtc: string
  status: 'Confirmed' | 'Cancelled'
  patientName: string
  visitType: VisitType
  location: string | null
}
export interface BookingRequest {
  doctorId: number
  visitType: VisitType
  startUtc: string
  patientName: string
  patientEmail: string
  patientPhone: string
}

export class ApiError extends Error {
  constructor(public status: number, message: string) {
    super(message)
  }
}

async function call<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response
  try {
    response = await fetch(`/api${path}`, init)
  } catch {
    throw new ApiError(0, 'Could not reach the server. Check your connection and try again.')
  }
  if (response.ok) return (response.status === 204 ? undefined : await response.json()) as T

  const problem = await response.json().catch(() => null)
  const fieldErrors = problem?.errors ? Object.values<string[]>(problem.errors).flat().join(' ') : ''
  throw new ApiError(response.status, fieldErrors || problem?.detail || 'Something went wrong. Please try again.')
}

export const api = {
  clinic: () => call<Clinic>('/clinic'),
  locations: () => call<Location[]>('/locations'),
  doctors: () => call<Doctor[]>('/doctors'),
  slots: (doctorId: number, date: string) => call<string[]>(`/doctors/${doctorId}/slots?date=${date}`),
  book: (request: BookingRequest) =>
    call<Appointment>('/appointments', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(request),
    }),
  appointment: (token: string) => call<Appointment>(`/appointments/${encodeURIComponent(token)}`),
  cancel: (token: string) => call<void>(`/appointments/${encodeURIComponent(token)}/cancel`, { method: 'POST' }),
}
