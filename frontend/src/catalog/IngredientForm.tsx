import { useState, type FormEvent } from 'react'
import { Button } from '../components/Button'
import { NumberField, SelectField, TextField } from '../components/Field'
import { decimalInput, unitLabel } from '../lib/format'
import { fieldError, generalError } from '../lib/messages'
import { useSaveIngredient, useUnits } from './api'
import { categories, categoryLabels, type Ingredient } from './types'

export function IngredientForm({ ingredient, onDone }: { ingredient?: Ingredient; onDone: (saved: Ingredient) => void }) {
  const units = useUnits()
  const save = useSaveIngredient()
  const baseUnits = units.data?.filter((u) => u.factorToBase === '1') ?? []
  const [form, setForm] = useState({
    name: ingredient?.name ?? '',
    category: ingredient?.category ?? 'ingredient',
    baseUnitId: ingredient?.baseUnitId ?? '',
    isStockable: ingredient?.isStockable ?? true,
    minStock: ingredient?.minStock ?? '',
    notes: ingredient?.notes ?? '',
  })
  const baseUnitId = form.baseUnitId || baseUnits[0]?.id || ''

  const onSubmit = (event: FormEvent) => {
    event.preventDefault()
    save.mutate(
      { id: ingredient?.id, ...form, baseUnitId, minStock: decimalInput(form.minStock) },
      { onSuccess: onDone },
    )
  }

  const error = generalError(save.error)

  return (
    <form onSubmit={onSubmit} className="grid gap-4 sm:grid-cols-2">
      <TextField id="ingredient-name" label="Nombre" value={form.name} required maxLength={100} error={fieldError(save.error, 'name')}
        onChange={(e) => setForm({ ...form, name: e.target.value })} />
      <SelectField id="ingredient-category" label="Categoría" value={form.category}
        error={fieldError(save.error, 'category')}
        onChange={(e) => setForm({ ...form, category: e.target.value as Ingredient['category'] })}>
        {categories.map((c) => <option key={c} value={c}>{categoryLabels[c]}</option>)}
      </SelectField>
      <SelectField id="ingredient-unit" label="Unidad base" value={baseUnitId}
        error={fieldError(save.error, 'baseUnitId')}
        onChange={(e) => setForm({ ...form, baseUnitId: e.target.value })}>
        {baseUnits.map((u) => <option key={u.id} value={u.id}>{u.name} ({unitLabel(u.code)})</option>)}
      </SelectField>
      <NumberField id="ingredient-min" label="Mínimo (opcional)" decimals={3} allowZero max={100000} value={form.minStock}
        error={fieldError(save.error, 'minStock')}
        onChange={(e) => setForm({ ...form, minStock: e.target.value })} />
      <label className="flex items-start gap-3 text-sm text-coffee-800 sm:col-span-2">
        <input type="checkbox" className="mt-0.5 h-5 w-5 accent-coffee-800" checked={form.isStockable}
          onChange={(e) => setForm({ ...form, isStockable: e.target.checked })} />
        <span>
          <span className="block font-medium">Lleva inventario</span>
          <span className="block text-coffee-500">
            Se cuenta en los conteos y las recetas lo descuentan al producir. Quítalo para lo que no quieras contar
            (por ejemplo, gas o bolsas): las recetas solo lo suman al costo. Si tiene existencias, primero llévalas a cero.
          </span>
        </span>
      </label>
      <div className="sm:col-span-2">
        <TextField id="ingredient-notes" label="Notas (opcional)" value={form.notes} maxLength={500}
          error={fieldError(save.error, 'notes')}
          onChange={(e) => setForm({ ...form, notes: e.target.value })} />
      </div>
      {error && <p role="alert" className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-800 sm:col-span-2">{error}</p>}
      <div className="sm:col-span-2">
        <Button type="submit" disabled={save.isPending || !baseUnitId}>
          {save.isPending ? 'Guardando…' : ingredient ? 'Guardar cambios' : 'Agregar ingrediente'}
        </Button>
      </div>
    </form>
  )
}
