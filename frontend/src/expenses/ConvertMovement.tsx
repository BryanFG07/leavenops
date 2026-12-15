import { useState } from 'react'
import { Link } from 'react-router'
import { errorMessage } from '../lib/messages'
import { ApiError } from '../lib/api'
import { useConvertMovement, useExpenseCategories } from './expensesApi'
import { PersonPicker } from './PersonPicker'

// Admin only: records a cashier's withdrawal as an expense, without another register movement.
export function ConvertMovement({ movementId, expenseId }: { movementId: string; expenseId: string | null | undefined }) {
  const categories = useExpenseCategories()
  const convert = useConvertMovement()
  const [open, setOpen] = useState(false)
  const [categoryId, setCategoryId] = useState('')
  const [personId, setPersonId] = useState('')
  // Wages always say who was paid.
  const wages = categories.data?.find((c) => c.id === categoryId)?.isWages ?? false

  if (expenseId) {
    return <Link to={`/gastos/${expenseId}`} className="text-sm font-semibold text-coffee-700 underline">Ver gasto</Link>
  }
  if (!open) {
    return (
      <button type="button" onClick={() => setOpen(true)} className="text-sm font-semibold text-coffee-700 underline">
        Convertir en gasto
      </button>
    )
  }

  return (
    <span className="flex flex-wrap items-center gap-2">
      <select aria-label="Categoría del gasto" value={categoryId} onChange={(e) => setCategoryId(e.target.value)}
        className="rounded-lg border border-cream-300 bg-white px-2 py-1 text-sm">
        <option value="">Categoría…</option>
        {categories.data?.filter((c) => c.isActive).map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
      </select>
      {wages && (
        <span className="w-full">
          <PersonPicker id={`convert-person-${movementId}`} value={personId} required onChange={(p) => setPersonId(p?.id ?? '')} />
        </span>
      )}
      <button type="button" disabled={!categoryId || (wages && !personId) || convert.isPending}
        onClick={() => convert.mutate({ movementId, categoryId, personId: wages ? personId : null })}
        className="rounded-lg bg-coffee-800 px-3 py-1 text-sm font-semibold text-cream-50 disabled:opacity-50">
        Convertir
      </button>
      {convert.error && (
        <span role="alert" className="text-sm text-red-800">
          {convert.error instanceof ApiError && convert.error.code ? errorMessage(convert.error.code) : errorMessage(undefined)}
        </span>
      )}
    </span>
  )
}
