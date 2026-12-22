import { useEffect, useRef, useState, type ReactNode } from 'react'

export function ConfirmDialog({ title, confirmText, onConfirm, onClose, explain, children }: {
  title: string
  confirmText: string
  onConfirm: () => Promise<void>
  onClose: () => void
  explain: (e: unknown) => string
  children: ReactNode
}) {
  const dialog = useRef<HTMLDialogElement>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  useEffect(() => dialog.current?.showModal(), [])

  async function confirm() {
    setBusy(true)
    setError('')
    try {
      await onConfirm()
    } catch (e) {
      setError(explain(e))
      setBusy(false)
    }
  }

  return (
    <dialog ref={dialog} aria-labelledby="confirm-title" onClose={onClose}>
      <h2 id="confirm-title">{title}</h2>
      {children}
      {error && <p className="error" role="alert">{error}</p>}
      <div className="actions">
        <button className="danger" disabled={busy} onClick={confirm}>{confirmText}</button>
        <button className="secondary" disabled={busy} autoFocus onClick={onClose}>Go back</button>
      </div>
    </dialog>
  )
}
