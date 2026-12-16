import {
  useEffect, useLayoutEffect, useRef, useState,
  type ChangeEvent, type InputHTMLAttributes, type SelectHTMLAttributes,
} from 'react'

import { numberProblem, sanitizeNumber, validityMessage } from '../lib/validation'

const inputClass =
  'w-full rounded-xl border border-cream-300 bg-white px-4 py-3 text-base text-ink outline-none transition focus:border-coffee-500 focus:ring-2 focus:ring-coffee-400/30 aria-invalid:border-red-700'

interface FieldProps {
  label: string
  error?: string
}

// Shows the field's own check once the user left it or tried to save, and keeps it up to date.
// `value` re-runs the check after every edit (and after NumberField's range check, set in a layout effect).
function useFieldCheck<T extends HTMLInputElement | HTMLSelectElement>(value: unknown) {
  const ref = useRef<T | null>(null)
  const [touched, setTouched] = useState(false)
  const [message, setMessage] = useState<string>()

  const previous = useRef(value)

  useEffect(() => {
    const changed = previous.current !== value
    previous.current = value
    if (!touched || !ref.current) return
    // A form cleared by code after saving (field emptied while not focused) starts fresh, without errors.
    // Emptying it by hand keeps the focus, so the "required" message still shows.
    if (changed && (value === '' || value == null) && document.activeElement !== ref.current) {
      setTouched(false)
      setMessage(undefined)
      return
    }
    setMessage(validityMessage(ref.current))
  }, [touched, value])

  function setRef(el: T | null) {
    ref.current = el
  }

  return {
    setRef,
    message: touched ? message : undefined,
    onInvalid: (e: React.FormEvent<T>) => {
      e.preventDefault()
      setTouched(true)
      setMessage(validityMessage(e.currentTarget))
    },
    onBlur: (el: T) => {
      if (el.value === '') return
      setTouched(true)
      setMessage(validityMessage(el))
    },
  }
}

type TextFieldProps = FieldProps & InputHTMLAttributes<HTMLInputElement>

export function TextField({ label, error, id, onInvalid, onBlur, ...props }: TextFieldProps) {
  const { setRef, message, onInvalid: checkInvalid, onBlur: checkBlur } = useFieldCheck<HTMLInputElement>(props.value)
  const shown = error ?? message
  return (
    <div>
      <label className="mb-1.5 block text-sm font-medium text-coffee-800" htmlFor={id}>{label}</label>
      <input id={id} ref={setRef} className={inputClass} aria-invalid={shown ? true : undefined}
        aria-describedby={shown && id ? `${id}-error` : undefined}
        onInvalid={(e) => { checkInvalid(e); onInvalid?.(e) }}
        onBlur={(e) => { checkBlur(e.currentTarget); onBlur?.(e) }}
        {...props} />
      {shown && <span id={id ? `${id}-error` : undefined} className="mt-1 block text-sm text-red-800">{shown}</span>}
    </div>
  )
}

interface NumberFieldProps extends FieldProps, Omit<InputHTMLAttributes<HTMLInputElement>, 'type' | 'inputMode' | 'max' | 'min'> {
  // 2 for money; 3 for kitchen quantities; 0 for pieces and days.
  decimals?: number
  // Zero is only valid where stated (an empty opening float, a counted cash of $0, a rest day of $0).
  allowZero?: boolean
  min?: number
  max?: number
}

// Money and quantities: numeric keyboard on phones, only valid characters, and range checks
// (greater than zero by default) that block the form like any other built-in check.
export function NumberField({ decimals = 2, allowZero = false, min, max = 1_000_000, value, onChange, ...props }: NumberFieldProps) {
  const text = String(value ?? '')

  // Layout effect: runs before the field re-reads its validity in a passive effect.
  useLayoutEffect(() => {
    const el = props.id ? document.getElementById(props.id) : null
    if (el instanceof HTMLInputElement) el.setCustomValidity(numberProblem(text, { allowZero, min, max }) ?? '')
  }, [text, allowZero, min, max, props.id])

  function handleChange(e: ChangeEvent<HTMLInputElement>) {
    const clean = sanitizeNumber(e.target.value, decimals)
    if (clean !== e.target.value) e.target.value = clean
    onChange?.(e)
  }

  return (
    <TextField {...props} type="text" inputMode={decimals === 0 ? 'numeric' : 'decimal'} autoComplete="off"
      value={value} onChange={handleChange} />
  )
}

export function SelectField({
  label,
  error,
  id,
  children,
  onInvalid,
  onBlur,
  ...props
}: FieldProps & SelectHTMLAttributes<HTMLSelectElement>) {
  const { setRef, message, onInvalid: checkInvalid, onBlur: checkBlur } = useFieldCheck<HTMLSelectElement>(props.value)
  const shown = error ?? message
  return (
    <div>
      <label className="mb-1.5 block text-sm font-medium text-coffee-800" htmlFor={id}>{label}</label>
      <select id={id} ref={setRef} className={inputClass} aria-invalid={shown ? true : undefined}
        aria-describedby={shown && id ? `${id}-error` : undefined}
        onInvalid={(e) => { checkInvalid(e); onInvalid?.(e) }}
        onBlur={(e) => { checkBlur(e.currentTarget); onBlur?.(e) }}
        {...props}>
        {children}
      </select>
      {shown && <span id={id ? `${id}-error` : undefined} className="mt-1 block text-sm text-red-800">{shown}</span>}
    </div>
  )
}
