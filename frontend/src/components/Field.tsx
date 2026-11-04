import type { InputHTMLAttributes, SelectHTMLAttributes } from 'react'

const inputClass =
  'w-full rounded-xl border border-cream-300 bg-white px-4 py-3 text-base text-ink outline-none transition focus:border-coffee-500 focus:ring-2 focus:ring-coffee-400/30 aria-invalid:border-red-700'

interface FieldProps {
  label: string
  error?: string
}

export function TextField({ label, error, id, ...props }: FieldProps & InputHTMLAttributes<HTMLInputElement>) {
  return (
    <label className="block" htmlFor={id}>
      <span className="mb-1.5 block text-sm font-medium text-coffee-800">{label}</span>
      <input id={id} className={inputClass} aria-invalid={error ? true : undefined} {...props} />
      {error && <span className="mt-1 block text-sm text-red-800">{error}</span>}
    </label>
  )
}

export function SelectField({
  label,
  error,
  id,
  children,
  ...props
}: FieldProps & SelectHTMLAttributes<HTMLSelectElement>) {
  return (
    <label className="block" htmlFor={id}>
      <span className="mb-1.5 block text-sm font-medium text-coffee-800">{label}</span>
      <select id={id} className={inputClass} aria-invalid={error ? true : undefined} {...props}>
        {children}
      </select>
      {error && <span className="mt-1 block text-sm text-red-800">{error}</span>}
    </label>
  )
}
