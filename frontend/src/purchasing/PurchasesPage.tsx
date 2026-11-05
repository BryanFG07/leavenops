import { useState } from 'react'
import { Link } from 'react-router'
import { useIngredients, useSuppliers } from '../catalog/api'
import { SelectField, TextField } from '../components/Field'
import { businessToday, monthStart } from '../lib/businessDate'
import { formatDate, formatMoney } from '../lib/format'
import { usePurchases, type PurchaseFilters } from './api'
import { PurchasingTabs } from './PurchasingTabs'
import { paymentMethodLabels } from './types'

export function PurchasesPage() {
  const today = businessToday()
  const [filters, setFilters] = useState<PurchaseFilters>({
    from: monthStart(today),
    to: today,
    supplierId: '',
    ingredientId: '',
    page: 1,
  })
  const purchases = usePurchases(filters)
  const suppliers = useSuppliers()
  const ingredients = useIngredients()
  const update = (patch: Partial<PurchaseFilters>) => setFilters({ ...filters, ...patch, page: patch.page ?? 1 })
  const pages = purchases.data ? Math.max(1, Math.ceil(purchases.data.totalCount / purchases.data.pageSize)) : 1

  return (
    <div>
      <PurchasingTabs />

      <Link to="/compras/nueva"
        className="flex min-h-14 w-full items-center justify-center rounded-xl bg-coffee-800 text-lg font-semibold text-cream-50 hover:bg-coffee-700">
        + Nueva compra
      </Link>

      <section className="mt-4 grid gap-3 rounded-2xl border border-cream-200 bg-white p-4 sm:grid-cols-4">
        <TextField id="filter-from" label="Desde" type="date" value={filters.from} onChange={(e) => update({ from: e.target.value })} />
        <TextField id="filter-to" label="Hasta" type="date" value={filters.to} onChange={(e) => update({ to: e.target.value })} />
        <SelectField id="filter-supplier" label="Proveedor" value={filters.supplierId}
          onChange={(e) => update({ supplierId: e.target.value })}>
          <option value="">Todos</option>
          {suppliers.data?.map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}
        </SelectField>
        <SelectField id="filter-ingredient" label="Ingrediente" value={filters.ingredientId}
          onChange={(e) => update({ ingredientId: e.target.value })}>
          <option value="">Todos</option>
          {ingredients.data?.map((i) => <option key={i.id} value={i.id}>{i.name}</option>)}
        </SelectField>
      </section>

      <div className="mt-4 flex items-baseline justify-between px-1">
        <p className="text-coffee-600">{purchases.data ? `${purchases.data.totalCount} ${purchases.data.totalCount === 1 ? 'compra' : 'compras'}` : ' '}</p>
        <p className="text-lg">
          <span className="text-coffee-600">Total del periodo </span>
          <strong className="text-coffee-800" data-testid="period-total">{formatMoney(purchases.data?.periodTotal)}</strong>
        </p>
      </div>

      <section className="mt-2 space-y-2">
        {purchases.isPending && <p className="text-coffee-600">Cargando…</p>}
        {purchases.isError && <p className="text-red-800">No se pudo cargar la lista.</p>}
        {purchases.data?.items.length === 0 && (
          <p className="rounded-2xl border border-dashed border-cream-300 bg-white p-6 text-center text-coffee-600">
            No hay compras en este periodo.
          </p>
        )}
        {purchases.data?.items.map((p) => {
          const cancelled = p.status === 'cancelled'
          return (
            <Link key={p.id} to={`/compras/${p.id}`}
              className={`block rounded-2xl border border-cream-200 bg-white p-4 hover:border-coffee-400 ${cancelled ? 'opacity-60' : ''}`}>
              <div className="flex items-start justify-between gap-3">
                <div className={cancelled ? 'line-through' : ''}>
                  <p className="font-semibold text-ink">{p.supplierName}</p>
                  <p className="text-sm text-coffee-600">
                    {p.folio} · {formatDate(p.purchasedOn)} · {p.itemCount} {p.itemCount === 1 ? 'producto' : 'productos'}
                  </p>
                </div>
                <div className="text-right">
                  <p className={`font-semibold text-coffee-800 ${cancelled ? 'line-through' : ''}`}>{formatMoney(p.total)}</p>
                  <span className="text-xs text-coffee-600">{cancelled ? 'Cancelada' : paymentMethodLabels[p.paymentMethod]}</span>
                </div>
              </div>
            </Link>
          )
        })}
      </section>

      {pages > 1 && (
        <nav className="mt-4 flex items-center justify-center gap-4" aria-label="Páginas">
          <button className="rounded-lg px-3 py-2 text-coffee-700 disabled:opacity-40" disabled={filters.page <= 1}
            onClick={() => update({ page: filters.page - 1 })}>← Anterior</button>
          <span className="text-sm text-coffee-600">Página {filters.page} de {pages}</span>
          <button className="rounded-lg px-3 py-2 text-coffee-700 disabled:opacity-40" disabled={filters.page >= pages}
            onClick={() => update({ page: filters.page + 1 })}>Siguiente →</button>
        </nav>
      )}
    </div>
  )
}
