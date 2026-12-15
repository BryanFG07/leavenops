import { useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router'
import { Button } from '../components/Button'
import { NumberField, SelectField, TextField } from '../components/Field'
import { decimalInput, formatDate, formatMoney, formatQuantity, unitLabel } from '../lib/format'
import { fieldError, generalError } from '../lib/messages'
import { PriceHistory } from '../purchasing/PriceHistory'
import { PurchasingTabs } from '../purchasing/PurchasingTabs'
import { useCreatePackage, useIngredient, usePackages, useSetActive, useUnits } from './api'
import { IngredientForm } from './IngredientForm'
import { categoryLabels, type Ingredient } from './types'

export function IngredientDetailPage() {
  const { id = '' } = useParams()
  const ingredient = useIngredient(id)

  return (
    <div>
      <PurchasingTabs />
      <Link to="/compras/ingredientes" className="text-sm text-coffee-600 underline-offset-4 hover:underline">
        ← Ingredientes
      </Link>
      {ingredient.isPending && <p className="mt-4 text-coffee-600">Cargando…</p>}
      {ingredient.isError && <p className="mt-4 text-red-800">No se encontró el ingrediente.</p>}
      {ingredient.data && <IngredientDetail ingredient={ingredient.data} />}
    </div>
  )
}

function IngredientDetail({ ingredient }: { ingredient: Ingredient }) {
  const [editing, setEditing] = useState(false)
  const setActive = useSetActive('ingredients')

  return (
    <div className="mt-3 space-y-6">
      <section className="rounded-2xl border border-cream-200 bg-white p-5">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div>
            <h2 className="text-2xl font-semibold text-coffee-800">{ingredient.name}</h2>
            <p className="text-coffee-600">
              {categoryLabels[ingredient.category]} · se mide en {unitLabel(ingredient.baseUnitCode)}
              {!ingredient.isActive && ' · inactivo'}
            </p>
          </div>
          <div className="flex gap-2">
            <Button variant="ghost" onClick={() => setEditing((v) => !v)}>{editing ? 'Cerrar' : 'Editar'}</Button>
            <Button variant="ghost" disabled={setActive.isPending}
              onClick={() => setActive.mutate({ id: ingredient.id, isActive: !ingredient.isActive })}>
              {ingredient.isActive ? 'Desactivar' : 'Activar'}
            </Button>
          </div>
        </div>
        <dl className="mt-4 grid grid-cols-2 gap-3 text-sm sm:grid-cols-3">
          <div>
            <dt className="text-coffee-500">Último costo</dt>
            <dd className="font-medium text-ink">
              {ingredient.lastUnitCost ? `${formatMoney(ingredient.lastUnitCost)}/${unitLabel(ingredient.baseUnitCode)}` : '—'}
            </dd>
          </div>
          <div>
            <dt className="text-coffee-500">Última compra</dt>
            <dd className="font-medium text-ink">{formatDate(ingredient.lastPurchasedOn)}</dd>
          </div>
          <div>
            <dt className="text-coffee-500">Mínimo</dt>
            <dd className="font-medium text-ink">{formatQuantity(ingredient.minStock, ingredient.baseUnitCode)}</dd>
          </div>
        </dl>
        {ingredient.notes && <p className="mt-3 text-sm text-coffee-700">{ingredient.notes}</p>}
        {editing && (
          <div className="mt-5 border-t border-cream-200 pt-5">
            <IngredientForm ingredient={ingredient} onDone={() => setEditing(false)} />
          </div>
        )}
      </section>

      <PackagesSection ingredient={ingredient} />
      <PriceHistory ingredient={ingredient} />
    </div>
  )
}

function PackagesSection({ ingredient }: { ingredient: Ingredient }) {
  const packages = usePackages(ingredient.id)
  const units = useUnits()
  const create = useCreatePackage()
  const deactivate = useSetActive('packages')
  const dimension = units.data?.find((u) => u.id === ingredient.baseUnitId)?.dimension
  const compatible = units.data?.filter((u) => u.dimension === dimension) ?? []
  const emptyForm = { name: '', brand: '', size: '', unitId: '', isBulk: false }
  const [form, setForm] = useState(emptyForm)
  const unitId = form.unitId || ingredient.baseUnitId

  const onSubmit = (event: FormEvent) => {
    event.preventDefault()
    create.mutate({ ingredientId: ingredient.id, ...form, size: decimalInput(form.size), unitId }, { onSuccess: () => setForm(emptyForm) })
  }

  return (
    <section className="rounded-2xl border border-cream-200 bg-white p-5">
      <h2 className="text-lg font-semibold text-coffee-800">Presentaciones</h2>
      <p className="text-sm text-coffee-600">Atajos para capturar compras más rápido.</p>
      <ul className="mt-3 divide-y divide-cream-200">
        {packages.data?.length === 0 && <li className="py-2 text-sm text-coffee-600">Sin presentaciones guardadas.</li>}
        {packages.data?.map((p) => (
          <li key={p.id} className="flex items-center justify-between gap-3 py-2">
            <span>
              {p.isBulk ? 'A granel' : `${p.name} ${formatQuantity(p.size, p.unitCode)}`}
              {p.brand && <span className="text-coffee-600"> · {p.brand}</span>}
            </span>
            <button className="text-sm text-coffee-600 underline-offset-4 hover:underline"
              onClick={() => deactivate.mutate({ id: p.id, isActive: false })}>
              Quitar
            </button>
          </li>
        ))}
      </ul>

      <form onSubmit={onSubmit} className="mt-4 grid gap-3 border-t border-cream-200 pt-4 sm:grid-cols-4">
        <TextField id="package-name" label="Nombre" placeholder="Costal" value={form.name} required maxLength={60}
          error={fieldError(create.error, 'name')} onChange={(e) => setForm({ ...form, name: e.target.value })} />
        <TextField id="package-brand" label="Marca (opcional)" value={form.brand} maxLength={60}
          error={fieldError(create.error, 'brand')} onChange={(e) => setForm({ ...form, brand: e.target.value })} />
        <NumberField id="package-size" label="Contenido" decimals={3} max={100000} required value={form.size}
          error={fieldError(create.error, 'size')} onChange={(e) => setForm({ ...form, size: e.target.value })} />
        <SelectField id="package-unit" label="Unidad" value={unitId}
          error={fieldError(create.error, 'unitId')} onChange={(e) => setForm({ ...form, unitId: e.target.value })}>
          {compatible.map((u) => <option key={u.id} value={u.id}>{unitLabel(u.code)}</option>)}
        </SelectField>
        <label className="flex items-center gap-2 text-sm text-coffee-800 sm:col-span-4">
          <input type="checkbox" checked={form.isBulk} onChange={(e) => setForm({ ...form, isBulk: e.target.checked })} />
          A granel (se captura el peso, no el número de envases)
        </label>
        {generalError(create.error) && (
          <p role="alert" className="text-sm text-red-800 sm:col-span-4">{generalError(create.error)}</p>
        )}
        <div className="sm:col-span-4">
          <Button type="submit" variant="ghost" disabled={create.isPending}>+ Agregar presentación</Button>
        </div>
      </form>
    </section>
  )
}
