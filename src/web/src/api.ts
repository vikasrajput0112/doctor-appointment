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
export interface Slot { startUtc: string; available: boolean }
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

export interface AdminAppointment {
  id: string
  patientName: string
  patientPhone: string
  patientEmail: string | null
  doctorName: string
  department: string
  visitType: VisitType
  location: string | null
  startUtc: string
  createdUtc: string
  status: 'Confirmed' | 'Cancelled'
  /** The admin who registered a walk-in patient. */
  addedBy: string | null
}
export interface WalkIn {
  doctorId: number
  startUtc: string
  patientName: string
  patientPhone: string
  patientEmail: string | null
}
export interface DoctorDetails {
  name: string
  department: string
  specialty: string
  /** Null for doctors who only consult online. */
  city: string | null
  slotMinutes: number
  days: string[]
  sessions: { start: string; end: string }[]
}
export interface AdminDoctor extends DoctorDetails { id: number; isActive: boolean; upcomingAppointments: number }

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

const json = (method: string, body: unknown): RequestInit => ({
  method, headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body),
})

export const api = {
  clinic: () => call<Clinic>('/clinic'),
  locations: () => call<Location[]>('/locations'),
  doctors: () => call<Doctor[]>('/doctors'),
  slots: (doctorId: number, date: string) => call<Slot[]>(`/doctors/${doctorId}/slots?date=${date}`),
  book: (request: BookingRequest) =>
    call<Appointment>('/appointments', json('POST', request)),
  appointment: (token: string) => call<Appointment>(`/appointments/${encodeURIComponent(token)}`),
  cancel: (token: string) => call<void>(`/appointments/${encodeURIComponent(token)}/cancel`, { method: 'POST' }),
  admin: {
    me: () => call<{ username: string }>('/admin/me'),
    login: (username: string, password: string) =>
      call<{ username: string }>('/admin/login', json('POST', { username, password })),
    logout: () => call<void>('/admin/logout', { method: 'POST' }),
    appointments: (from: string, to: string) =>
      call<AdminAppointment[]>(`/admin/appointments?from=${from}&to=${to}`),
    addWalkIn: (patient: WalkIn) => call<Appointment>('/admin/appointments', json('POST', patient)),
    cancelAppointment: (id: string) => call<void>(`/admin/appointments/${id}/cancel`, { method: 'POST' }),
    deleteAppointment: (id: string) => call<void>(`/admin/appointments/${id}`, { method: 'DELETE' }),
    doctors: () => call<AdminDoctor[]>('/admin/doctors'),
    addDoctor: (doctor: DoctorDetails) => call<{ id: number }>('/admin/doctors', json('POST', doctor)),
    updateDoctor: (id: number, doctor: DoctorDetails) => call<void>(`/admin/doctors/${id}`, json('PUT', doctor)),
    offboard: (id: number, cancelAppointments: boolean) =>
      call<void>(`/admin/doctors/${id}/offboard`, json('POST', { cancelAppointments })),
    onboard: (id: number) => call<void>(`/admin/doctors/${id}/onboard`, { method: 'POST' }),
    slots: (doctorId: number, date: string) => call<Slot[]>(`/admin/doctors/${doctorId}/slots?date=${date}`),
  },
}
