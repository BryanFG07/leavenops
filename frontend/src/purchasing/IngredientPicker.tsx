import { useState } from 'react'
import type { Ingredient } from '../catalog/types'
import { searchKey } from '../lib/search'

// Type a few letters ("har…") and tap the ingredient.
export function IngredientPicker({
  id,
  ingredients,
  selected,
  error,
  onSelect,
}: {
  id: string
  ingredients: Ingredient[]
  selected: Ingredient | undefined
  error?: string
  onSelect: (ingredient: Ingredient | null) => void
}) {
  const [query, setQuery] = useState('')

  if (selected) {
    return (
      <div className="flex items-center justify-between gap-3 rounded-xl bg-cream-100 px-4 py-3">
        <span className="font-semibold text-coffee-800">{selected.name}</span>
        <button type="button" className="text-sm text-coffee-600 underline-offset-4 hover:underline" onClick={() => onSelect(null)}>
          Cambiar
        </button>
      </div>
    )
  }

  const key = searchKey(query)
  const matches = key ? ingredients.filter((i) => i.isActive && searchKey(i.name).includes(key)).slice(0, 6) : []

  return (
    <div>
      <label htmlFor={id} className="mb-1.5 block text-sm font-medium text-coffee-800">Ingrediente</label>
      <input
        id={id}
        value={query}
        autoComplete="off"
        placeholder="Escribe para buscar…"
        aria-invalid={error ? true : undefined}
        onChange={(e) => setQuery(e.target.value)}
        className="w-full rounded-xl border border-cream-300 bg-white px-4 py-3 outline-none focus:border-coffee-500 aria-invalid:border-red-700"
      />
      {error && <span className="mt-1 block text-sm text-red-800">{error}</span>}
      {matches.length > 0 && (
        <div className="mt-2 flex flex-wrap gap-2">
          {matches.map((i) => (
            <button key={i.id} type="button" onClick={() => onSelect(i)}
              className="rounded-full border border-cream-300 bg-white px-3 py-1.5 text-sm text-coffee-800 hover:border-coffee-500">
              {i.name}
            </button>
          ))}
        </div>
      )}
      {key && matches.length === 0 && <p className="mt-2 text-sm text-coffee-600">Sin resultados. Dalo de alta en Ingredientes.</p>}
    </div>
  )
}
