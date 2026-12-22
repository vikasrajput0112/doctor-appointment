import { createContext, useContext } from 'react'
import type { Clinic, Doctor, Location } from './api'

/** Loaded once when the site opens and shared by every page. */
export interface Site { clinic: Clinic; doctors: Doctor[]; locations: Location[] }

export const SiteContext = createContext<Site | null>(null)

export function useSite() {
  const site = useContext(SiteContext)!
  return {
    ...site,
    cityName: (id?: number | null) => site.locations.find((l) => l.id === id)?.name,
    departments: [...new Set(site.doctors.map((d) => d.department))].sort(),
  }
}

/** Builds a page address such as #/doctors?department=ENT, leaving out empty values. */
export function link(page: string, values: Record<string, string | number | null | undefined> = {}) {
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(values)) if (value) query.set(key, String(value))
  return `#/${page}${query.size ? `?${query}` : ''}`
}
