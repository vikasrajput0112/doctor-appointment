import { useCallback, useEffect, useRef, useState } from 'react'
import type { Slot } from './api'
import { formatTime } from './format'

/** Loads a doctor's times for a date and remembers which one is chosen. */
export function useSlots(
  load: (doctorId: number, date: string) => Promise<Slot[]>, doctorId: number | undefined, date: string,
  onError: (error: Error) => void,
) {
  const [slots, setSlots] = useState<Slot[]>()
  const [slot, setSlot] = useState<string>()
  const latestRequest = useRef(0)
  const report = useRef(onError)
  report.current = onError

  const reload = useCallback(async () => {
    // Ignore a slow reply for a doctor or date the user has already moved away from.
    const request = ++latestRequest.current
    setSlots(undefined)
    setSlot(undefined)
    if (!doctorId || !date) return
    try {
      const result = await load(doctorId, date)
      if (request === latestRequest.current) setSlots(result)
    } catch (e) {
      if (request === latestRequest.current) report.current(e as Error)
    }
  }, [load, doctorId, date])

  useEffect(() => void reload(), [reload])

  return { slots, slot, setSlot, reload }
}

export function SlotPicker({ slots, chosen, onChoose, timeZone }: {
  slots: Slot[]
  chosen?: string
  onChoose: (startUtc: string) => void
  timeZone: string
}) {
  if (slots.length === 0) return <p>No free times on this date. Please try another day.</p>
  return (
    <>
      {!slots.some((s) => s.available) && <p>Every time on this date is booked. Please try another day.</p>}
      <ul className="legend">
        <li className="free">Available</li>
        <li className="taken">Booked</li>
        <li className="chosen">Your choice</li>
      </ul>
      <div className="choices times" role="radiogroup" aria-label="Available times">
        {slots.map(({ startUtc, available }) => (
          <label key={startUtc} className={available ? 'choice free' : 'choice taken'}>
            <input type="radio" name="slot" required disabled={!available} checked={startUtc === chosen}
              onChange={() => onChoose(startUtc)} />
            <span>{formatTime(startUtc, timeZone)}{!available && <small>Booked</small>}</span>
          </label>
        ))}
      </div>
    </>
  )
}
