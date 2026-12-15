import { useState, type FormEvent } from 'react'
import { Button } from '../components/Button'
import { SelectField, TextField } from '../components/Field'
import { fieldError, generalError } from '../lib/messages'
import { ExpensesTabs } from './ExpensesTabs'
import { useExpenseCategories, useSaveExpenseCategory, useSetExpenseCategoryActive } from './expensesApi'
import { categoryTypeLabels, type ExpenseCategory, type ExpenseCategoryType } from './types'

export function ExpenseCategoriesPage() {
  const categories = useExpenseCategories()
  const setActive = useSetExpenseCategoryActive()
  const [editing, setEditing] = useState<ExpenseCategory | 'new' | null>(null)

  return (
    <div>
      <ExpensesTabs />
      <p className="mb-3 text-sm text-coffee-600">
        Los gastos operativos cuentan para saber si el negocio deja ganancia; los no operativos (como el retiro del dueño) se muestran aparte.
      </p>
      <Button onClick={() => setEditing('new')}>+ Categoría</Button>
      {editing && (
        <CategoryForm key={editing === 'new' ? 'new' : editing.id} category={editing === 'new' ? undefined : editing} onDone={() => setEditing(null)} />
      )}
      {categories.isPending && <p className="mt-3 text-coffee-600">Cargando…</p>}
      <ul className="mt-4 divide-y divide-cream-100 rounded-2xl border border-cream-200 bg-white">
        {categories.data?.map((c) => (
          <li key={c.id} className="flex flex-wrap items-center gap-2 px-4 py-3">
            <span className={`flex-1 ${c.isActive ? '' : 'opacity-50'}`}>
              <span className="font-semibold text-coffee-800">{c.name}</span>
              <span className="ml-2 text-sm text-coffee-500">{categoryTypeLabels[c.type]}{!c.isActive && ' · desactivada'}</span>
            </span>
            <Button variant="ghost" onClick={() => setEditing(c)}>Editar</Button>
            <Button variant="ghost" onClick={() => setActive.mutate({ id: c.id, isActive: !c.isActive })}>
              {c.isActive ? 'Desactivar' : 'Activar'}
            </Button>
          </li>
        ))}
      </ul>
    </div>
  )
}

function CategoryForm({ category, onDone }: { category?: ExpenseCategory; onDone: () => void }) {
  const save = useSaveExpenseCategory()
  const [name, setName] = useState(category?.name ?? '')
  const [type, setType] = useState<ExpenseCategoryType>(category?.type ?? 'operating')

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate({ id: category?.id, name, type }, { onSuccess: onDone })
  }

  return (
    <form onSubmit={submit} className="mt-4 space-y-3 rounded-2xl border border-cream-200 bg-white p-5">
      <TextField id="category-name" label="Nombre" autoComplete="off" required value={name} maxLength={60}
        onChange={(e) => setName(e.target.value)} error={fieldError(save.error, 'name')} />
      <SelectField id="category-type" label="Tipo" value={type} onChange={(e) => setType(e.target.value as ExpenseCategoryType)}>
        <option value="operating">Operativo</option>
        <option value="non_operating">No operativo</option>
      </SelectField>
      {save.error && !fieldError(save.error, 'name') && <p role="alert" className="text-sm text-red-800">{generalError(save.error)}</p>}
      <div className="flex gap-2">
        <Button type="submit" disabled={save.isPending}>{category ? 'Guardar' : 'Agregar categoría'}</Button>
        <Button type="button" variant="ghost" onClick={onDone}>Cancelar</Button>
      </div>
    </form>
  )
}
