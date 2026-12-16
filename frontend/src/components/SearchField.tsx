import { useRef } from 'react'

// Live search box. Matching is done by the caller with searchKey (accents and case ignored).
// Enter closes the phone keyboard so it does not cover the results or the bottom bar.
export function SearchField({
  label,
  value,
  onChange,
  className = '',
}: {
  label: string
  value: string
  onChange: (value: string) => void
  className?: string
}) {
  const input = useRef<HTMLInputElement>(null)

  return (
    <div className={`relative ${className}`}>
      <input
        ref={input}
        type="search"
        aria-label={label}
        placeholder={`${label}…`}
        value={value}
        autoComplete="off"
        enterKeyHint="search"
        onChange={(e) => onChange(e.target.value)}
        onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); input.current?.blur() } }}
        className="w-full rounded-xl border border-cream-300 bg-white py-3 pr-12 pl-4 outline-none focus:border-coffee-500 [&::-webkit-search-cancel-button]:hidden"
      />
      {value && (
        <button type="button" aria-label="Limpiar búsqueda" onClick={() => { onChange(''); input.current?.focus() }}
          className="absolute top-1/2 right-2 flex h-9 w-9 -translate-y-1/2 items-center justify-center rounded-full text-xl text-coffee-600 hover:bg-cream-100">
          ×
        </button>
      )}
    </div>
  )
}
