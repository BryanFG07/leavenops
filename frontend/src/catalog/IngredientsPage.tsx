import { useState } from 'react'
import { Link } from 'react-router'
import { Button } from '../components/Button'
import { formatDate, formatMoney, unitLabel } from '../lib/format'
import { searchKey } from '../lib/search'
import { PurchasingTabs } from '../purchasing/PurchasingTabs'
import { useIngredients } from './api'
import { IngredientForm } from './IngredientForm'
import { categoryLabels } from './types'

export function IngredientsPage() {
  const ingredients = useIngredients()
  const [search, setSearch] = useState('')
  const [adding, setAdding] = useState(false)

  const key = searchKey(search)
  const visible = (ingredients.data ?? []).filter((i) => searchKey(i.name).includes(key))

  return (
    <div>
      <PurchasingTabs />

      <div className="flex flex-col gap-3 sm:flex-row">
        <input
          type="search"
          aria-label="Buscar ingrediente"
          placeholder="Buscar ingrediente…"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          className="w-full rounded-xl border border-cream-300 bg-white px-4 py-3 outline-none focus:border-coffee-500"
        />
        <Button onClick={() => setAdding((v) => !v)} variant={adding ? 'ghost' : 'primary'} className="shrink-0">
          {adding ? 'Cerrar' : '+ Nuevo ingrediente'}
        </Button>
      </div>

      {adding && (
        <section className="mt-4 rounded-2xl border border-cream-200 bg-white p-5">
          <h2 className="mb-4 text-lg font-semibold text-coffee-800">Nuevo ingrediente</h2>
          <IngredientForm onDone={() => setAdding(false)} />
        </section>
      )}

      <section className="mt-4 overflow-hidden rounded-2xl border border-cream-200 bg-white">
        {ingredients.isPending && <p className="p-4 text-coffee-600">Cargando…</p>}
        {ingredients.isError && <p className="p-4 text-red-800">No se pudo cargar la lista.</p>}
        {ingredients.isSuccess && visible.length === 0 && (
          <p className="p-4 text-coffee-600">{search ? 'Ningún ingrediente coincide.' : 'Aún no hay ingredientes.'}</p>
        )}
        <ul className="divide-y divide-cream-200">
          {visible.map((i) => (
            <li key={i.id}>
              <Link to={`/compras/ingredientes/${i.id}`}
                className={`flex items-center justify-between gap-4 px-4 py-3 hover:bg-cream-50 ${i.isActive ? '' : 'opacity-60'}`}>
                <div className="min-w-0">
                  <p className="truncate font-medium text-ink">
                    {i.name}
                    {!i.isActive && <span className="ml-2 text-sm font-normal text-coffee-500">(inactivo)</span>}
                  </p>
                  <p className="text-sm text-coffee-600">{categoryLabels[i.category]}</p>
                </div>
                <div className="shrink-0 text-right text-sm">
                  <p className="font-medium text-coffee-800">
                    {i.lastUnitCost ? `${formatMoney(i.lastUnitCost)}/${unitLabel(i.baseUnitCode)}` : 'Sin compras'}
                  </p>
                  {i.lastPurchasedOn && <p className="text-coffee-500">{formatDate(i.lastPurchasedOn)}</p>}
                </div>
              </Link>
            </li>
          ))}
        </ul>
      </section>
    </div>
  )
}
