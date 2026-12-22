/** Initials stand in until the hospital supplies real photographs. */
export function DoctorAvatar({ name }: { name: string }) {
  const words = name.split(' ').filter((word) => !word.endsWith('.'))
  const initials = (words[0]?.[0] ?? '') + (words.length > 1 ? words[words.length - 1][0] : '')
  return <span className="avatar" aria-hidden="true">{initials}</span>
}
